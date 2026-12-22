import { type FormEvent, useEffect, useMemo, useRef, useState } from "react";
import {
  AlertTriangle,
  CheckCircle2,
  Clock,
  Play,
  QrCode,
  Square,
  Wrench,
  Zap
} from "lucide-react";
import { ApiRequestError, kpiApi } from "../api/kpiApi";
import type {
  AuxiliaryTask,
  AuxiliaryWorkLog,
  Employee,
  EmployeePayrollRowDto,
  Operation,
  Pallet
} from "../types/kpi";

interface WorkerTerminalViewProps {
  employees: Employee[];
  operations: Operation[];
  pallets: Pallet[];
  auxiliaryTasks: AuxiliaryTask[];
  auxiliaryLogs: AuxiliaryWorkLog[];
  employeeSummaries: EmployeePayrollRowDto[];
  onRefresh: () => Promise<void>;
}

interface FeedbackBanner {
  tone: "success" | "error" | "warning";
  title: string;
  detail: string;
}

const AUX_STATUS_LABELS: Record<string, string> = {
  auto_approved: "Авто-підтверджено",
  approved: "Підтверджено майстром",
  pending_approval: "Очікує підтвердження",
  rejected: "Відхилено",
  in_progress: "Виконується"
};

function formatElapsed(startedAt: string, nowMs: number): string {
  const diffSeconds = Math.max(0, Math.floor((nowMs - new Date(startedAt).getTime()) / 1000));
  const hours = Math.floor(diffSeconds / 3600);
  const minutes = Math.floor((diffSeconds % 3600) / 60);
  const seconds = diffSeconds % 60;
  const pad = (value: number) => String(value).padStart(2, "0");
  return `${pad(hours)}:${pad(minutes)}:${pad(seconds)}`;
}

function getMultiplierBadgeClass(multiplier: number): string {
  if (multiplier >= 1.15) {
    return "bg-emerald-500/20 text-emerald-300 ring-emerald-500/40";
  }
  if (multiplier >= 0.95) {
    return "bg-sky-500/20 text-sky-300 ring-sky-500/40";
  }
  return "bg-amber-500/20 text-amber-300 ring-amber-500/40";
}

export function WorkerTerminalView({
  employees,
  operations,
  pallets,
  auxiliaryTasks,
  auxiliaryLogs,
  employeeSummaries,
  onRefresh
}: WorkerTerminalViewProps) {
  const activeEmployees = useMemo(
    () => employees.filter((employee) => employee.isActive),
    [employees]
  );
  const activeOperations = useMemo(
    () => operations.filter((operation) => operation.isActive),
    [operations]
  );

  const [badgeFilter, setBadgeFilter] = useState("");
  const [selectedBadge, setSelectedBadge] = useState("");
  const [selectedOperationCode, setSelectedOperationCode] = useState("");
  const [palletQrCode, setPalletQrCode] = useState("");
  const [defectQty, setDefectQty] = useState("0");
  const [twoBeepMode, setTwoBeepMode] = useState(true);
  const [resetAfterScan, setResetAfterScan] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [feedback, setFeedback] = useState<FeedbackBanner | null>(null);
  const [nowMs, setNowMs] = useState(() => Date.now());
  const palletInputRef = useRef<HTMLInputElement | null>(null);

  const filteredEmployees = useMemo(() => {
    const query = badgeFilter.trim().toLowerCase();
    if (!query) {
      return activeEmployees;
    }
    return activeEmployees.filter(
      (employee) =>
        employee.badgeCode.toLowerCase().includes(query) ||
        employee.fullName.toLowerCase().includes(query)
    );
  }, [activeEmployees, badgeFilter]);

  useEffect(() => {
    if (!resetAfterScan && !selectedBadge && activeEmployees.length > 0) {
      setSelectedBadge(activeEmployees[0].badgeCode);
    }
  }, [activeEmployees, selectedBadge, resetAfterScan]);

  useEffect(() => {
    if (!selectedOperationCode && activeOperations.length > 0) {
      setSelectedOperationCode(activeOperations[0].code);
    }
  }, [activeOperations, selectedOperationCode]);

  const selectedEmployee = useMemo(
    () => activeEmployees.find((employee) => employee.badgeCode === selectedBadge) ?? null,
    [activeEmployees, selectedBadge]
  );

  const activeSession = useMemo(() => {
    if (!selectedEmployee) {
      return null;
    }
    return (
      auxiliaryLogs.find(
        (log) => log.employeeId === selectedEmployee.id && log.status === "in_progress"
      ) ?? null
    );
  }, [auxiliaryLogs, selectedEmployee]);

  useEffect(() => {
    if (!activeSession) {
      return;
    }
    const timer = window.setInterval(() => {
      setNowMs(Date.now());
    }, 1000);
    return () => window.clearInterval(timer);
  }, [activeSession]);

  const selectedSummary = useMemo(() => {
    if (!selectedEmployee) {
      return null;
    }
    return (
      employeeSummaries.find((row) => row.employeeId === selectedEmployee.id)?.summary ?? null
    );
  }, [employeeSummaries, selectedEmployee]);

  const microTasks = useMemo(
    () => auxiliaryTasks.filter((task) => task.isActive && task.isMicroTask),
    [auxiliaryTasks]
  );
  const timedTasks = useMemo(
    () => auxiliaryTasks.filter((task) => task.isActive && !task.isMicroTask),
    [auxiliaryTasks]
  );

  const focusPalletInput = () => {
    window.setTimeout(() => {
      palletInputRef.current?.focus();
    }, 0);
  };

  const handleScanSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const rawCode = palletQrCode.trim();
    if (!rawCode) {
      setFeedback({
        tone: "warning",
        title: "Поле QR порожнє",
        detail: "Відскануйте персональний бейдж або QR палети."
      });
      focusPalletInput();
      return;
    }

    if (twoBeepMode) {
      const normalized = rawCode.toUpperCase();
      const matchedEmployee = activeEmployees.find(
        (employee) =>
          (employee.qrToken && employee.qrToken.toUpperCase() === normalized) ||
          employee.badgeCode.toUpperCase() === normalized
      );

      if (matchedEmployee) {
        setSelectedBadge(matchedEmployee.badgeCode);
        setPalletQrCode("");
        setFeedback({
          tone: "success",
          title: `Пік 1 — Авторизовано: ${matchedEmployee.fullName} (${matchedEmployee.badgeCode})`,
          detail: "Тепер скануйте QR палети для миттєвого зарахування."
        });
        focusPalletInput();
        return;
      }

      if (normalized.startsWith("KPIW:")) {
        setPalletQrCode("");
        setFeedback({
          tone: "error",
          title: "Бейдж недійсний або перевипущений",
          detail: "Зверніться до майстра зміни, щоб отримати актуальний QR-бейдж."
        });
        focusPalletInput();
        return;
      }
    }

    if (!selectedEmployee || !selectedOperationCode) {
      setFeedback({
        tone: "warning",
        title: "Спочатку авторизуйтесь",
        detail: "Відскануйте свій персональний QR-бейдж або оберіть робітника зі списку."
      });
      setPalletQrCode("");
      focusPalletInput();
      return;
    }

    const parsedDefect = Number(defectQty);
    if (!Number.isFinite(parsedDefect) || parsedDefect < 0) {
      setFeedback({
        tone: "warning",
        title: "Некоректна кількість браку",
        detail: "Вкажіть невід'ємне число."
      });
      return;
    }

    setIsSubmitting(true);
    try {
      const outcome = await kpiApi.submitScan({
        badgeCode: selectedEmployee.qrToken || selectedEmployee.badgeCode,
        operationCode: selectedOperationCode,
        palletQrCode: rawCode,
        defectQty: parsedDefect
      });
      const goodQty = outcome.updatedStats?.goodQty ?? 0;
      const score = outcome.kpi?.score ?? 0;
      setFeedback({
        tone: "success",
        title: `Зараховано ${selectedEmployee.fullName}: ${rawCode}`,
        detail: `Придатні: ${goodQty.toFixed(2)} шт. | KPI операції: ${score.toFixed(2)}`
      });
      setPalletQrCode("");
      setDefectQty("0");
      if (resetAfterScan) {
        setSelectedBadge("");
      }
      await onRefresh();
    } catch (error) {
      if (error instanceof ApiRequestError) {
        setFeedback({
          tone:
            error.errorCode === "PACE_TOO_FAST" || error.errorCode === "PACE_WINDOW_EXCEEDED"
              ? "warning"
              : "error",
          title: error.errorCode ? `Відхилено (${error.errorCode})` : "Помилка сканування",
          detail: error.message
        });
      } else {
        setFeedback({
          tone: "error",
          title: "Помилка мережі",
          detail: "Не вдалося зв'язатися з сервером."
        });
      }
    } finally {
      setIsSubmitting(false);
      focusPalletInput();
    }
  };

  const handleMicroTask = async (task: AuxiliaryTask) => {
    if (!selectedBadge) {
      return;
    }
    setIsSubmitting(true);
    try {
      const log = await kpiApi.recordMicroTask(selectedBadge, task.code);
      setFeedback({
        tone: log.status === "pending_approval" ? "warning" : "success",
        title: `Мікрозадача: ${task.name}`,
        detail: `${log.durationMinutes.toFixed(1)} хв — ${AUX_STATUS_LABELS[log.status] ?? log.status}`
      });
      await onRefresh();
    } catch (error) {
      const detail = error instanceof ApiRequestError ? error.message : "Не вдалося записати задачу.";
      setFeedback({ tone: "error", title: "Помилка мікрозадачі", detail });
    } finally {
      setIsSubmitting(false);
      focusPalletInput();
    }
  };

  const handleStartTask = async (task: AuxiliaryTask) => {
    if (!selectedBadge) {
      return;
    }
    setIsSubmitting(true);
    try {
      await kpiApi.startAuxiliary(selectedBadge, task.code);
      setNowMs(Date.now());
      setFeedback({
        tone: "success",
        title: `Старт задачі: ${task.name}`,
        detail: "Таймер активний."
      });
      await onRefresh();
    } catch (error) {
      const detail = error instanceof ApiRequestError ? error.message : "Не вдалося запустити задачу.";
      setFeedback({ tone: "error", title: "Помилка запуску", detail });
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleStopTask = async () => {
    if (!selectedBadge) {
      return;
    }
    setIsSubmitting(true);
    try {
      const completed = await kpiApi.stopAuxiliary(selectedBadge);
      setFeedback({
        tone: completed.status === "pending_approval" ? "warning" : "success",
        title: "Сесію завершено",
        detail: `${completed.durationMinutes.toFixed(2)} хв — ${AUX_STATUS_LABELS[completed.status] ?? completed.status}`
      });
      await onRefresh();
    } catch (error) {
      const detail = error instanceof ApiRequestError ? error.message : "Не вдалося зупинити задачу.";
      setFeedback({ tone: "error", title: "Помилка зупинки", detail });
    } finally {
      setIsSubmitting(false);
      focusPalletInput();
    }
  };

  const activeTaskName = useMemo(() => {
    if (!activeSession) {
      return "";
    }
    return auxiliaryTasks.find((task) => task.id === activeSession.taskId)?.name ?? "Доп. задача";
  }, [activeSession, auxiliaryTasks]);

  return (
    <div className="grid gap-6 lg:grid-cols-12">
      <div className="space-y-6 lg:col-span-7">
        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5 shadow-lg">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2.5">
              <QrCode className="h-5 w-5 text-emerald-400" />
              <h2 className="text-lg font-semibold text-white">Сканування бейджа та палети</h2>
            </div>
            <div className="flex flex-wrap items-center gap-3 text-xs text-slate-300">
              <label className="flex items-center gap-1.5">
                <input
                  type="checkbox"
                  checked={twoBeepMode}
                  onChange={(event) => setTwoBeepMode(event.target.checked)}
                  className="rounded border-slate-600 bg-slate-950 text-emerald-500"
                />
                Режим «2 піки»
              </label>
              <label className="flex items-center gap-1.5">
                <input
                  type="checkbox"
                  checked={resetAfterScan}
                  onChange={(event) => setResetAfterScan(event.target.checked)}
                  className="rounded border-slate-600 bg-slate-950 text-amber-500"
                />
                Скидати після скану
              </label>
            </div>
          </div>

          {feedback && (
            <div
              className={`mb-4 flex items-start gap-3 rounded-xl border px-4 py-3 text-sm ${
                feedback.tone === "success"
                  ? "border-emerald-500/40 bg-emerald-500/10 text-emerald-200"
                  : feedback.tone === "warning"
                    ? "border-amber-500/40 bg-amber-500/10 text-amber-200"
                    : "border-rose-500/40 bg-rose-500/10 text-rose-200"
              }`}
            >
              {feedback.tone === "success" ? (
                <CheckCircle2 className="mt-0.5 h-5 w-5 shrink-0 text-emerald-400" />
              ) : (
                <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0" />
              )}
              <div>
                <div className="font-semibold">{feedback.title}</div>
                <div className="opacity-90">{feedback.detail}</div>
              </div>
            </div>
          )}

          <form onSubmit={(event) => void handleScanSubmit(event)} className="space-y-4">
            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label className="mb-1.5 block text-xs font-medium text-slate-400">
                  Швидкий пошук бейджа
                </label>
                <input
                  type="text"
                  value={badgeFilter}
                  onChange={(event) => setBadgeFilter(event.target.value)}
                  placeholder="Код або ПІБ..."
                  className="w-full rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1.5 block text-xs font-medium text-slate-400">
                  Робітник
                </label>
                <select
                  value={selectedBadge}
                  onChange={(event) => setSelectedBadge(event.target.value)}
                  className="w-full rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm text-white focus:border-emerald-500 focus:outline-none"
                >
                  <option value="">— Відскануйте бейдж —</option>
                  {filteredEmployees.map((employee) => (
                    <option key={employee.id} value={employee.badgeCode}>
                      {employee.badgeCode} — {employee.fullName}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-400">
                Поточна операція
              </label>
              <select
                value={selectedOperationCode}
                onChange={(event) => setSelectedOperationCode(event.target.value)}
                className="w-full rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm text-white focus:border-emerald-500 focus:outline-none"
              >
                {activeOperations.map((operation) => (
                  <option key={operation.id} value={operation.code}>
                    {operation.code} — {operation.name} (норма {operation.normPerHour}/год)
                  </option>
                ))}
              </select>
            </div>

            <div className="grid gap-4 sm:grid-cols-3">
              <div className="sm:col-span-2">
                <label className="mb-1.5 block text-xs font-medium text-slate-400">
                  {twoBeepMode
                    ? "Універсальне поле сканера (Бейдж KPIW:... або QR палети)"
                    : "QR-код палети"}
                </label>
                <input
                  ref={palletInputRef}
                  type="text"
                  autoFocus
                  list="pallet-qr-options"
                  value={palletQrCode}
                  onChange={(event) => setPalletQrCode(event.target.value)}
                  placeholder={twoBeepMode ? "Пік 1: бейдж → Пік 2: палета" : "Напр. PLT-RTX4070-001"}
                  className="w-full rounded-xl border border-emerald-500/40 bg-slate-950 px-4 py-3 text-base font-mono text-white placeholder-slate-500 focus:border-emerald-400 focus:outline-none focus:ring-2 focus:ring-emerald-500/20"
                />
                <datalist id="pallet-qr-options">
                  {pallets.slice(0, 50).map((pallet) => (
                    <option key={pallet.id} value={pallet.qrCode} />
                  ))}
                </datalist>
              </div>
              <div>
                <label className="mb-1.5 block text-xs font-medium text-slate-400">
                  Брак (шт.)
                </label>
                <input
                  type="number"
                  min="0"
                  step="1"
                  value={defectQty}
                  onChange={(event) => setDefectQty(event.target.value)}
                  className="w-full rounded-xl border border-slate-700 bg-slate-950 px-4 py-3 text-base tabular-nums text-white focus:border-emerald-500 focus:outline-none"
                />
              </div>
            </div>

            <button
              type="submit"
              disabled={isSubmitting}
              className="flex w-full items-center justify-center gap-2 rounded-xl bg-emerald-500 px-4 py-3 text-sm font-semibold text-slate-950 transition hover:bg-emerald-400 disabled:cursor-not-allowed disabled:opacity-50"
            >
              <QrCode className="h-4 w-4" />
              {isSubmitting ? "Збереження..." : "Обробити QR (Enter)"}
            </button>
          </form>
        </section>

        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5 shadow-lg">
          <div className="mb-4 flex items-center gap-2.5">
            <Wrench className="h-5 w-5 text-sky-400" />
            <h2 className="text-lg font-semibold text-white">Допоміжні задачі</h2>
          </div>

          {microTasks.length > 0 && (
            <div className="mb-5">
              <div className="mb-2 flex items-center gap-1.5 text-xs font-medium uppercase tracking-wider text-slate-400">
                <Zap className="h-3.5 w-3.5 text-amber-400" />
                1-клік мікрозадачі
              </div>
              <div className="grid gap-2.5 sm:grid-cols-2">
                {microTasks.map((task) => (
                  <button
                    key={task.id}
                    type="button"
                    disabled={isSubmitting || !selectedBadge}
                    onClick={() => void handleMicroTask(task)}
                    className="flex items-center justify-between rounded-xl border border-slate-700 bg-slate-950 px-4 py-3 text-left transition hover:border-amber-500/60 hover:bg-slate-800 disabled:opacity-50"
                  >
                    <div>
                      <div className="text-sm font-semibold text-white">{task.name}</div>
                      <div className="text-xs text-slate-400">{task.code}</div>
                    </div>
                    <span className="rounded-lg bg-amber-500/15 px-2 py-1 text-xs font-semibold tabular-nums text-amber-300">
                      +{task.fixedMinutes} хв
                    </span>
                  </button>
                ))}
              </div>
            </div>
          )}

          <div>
            <div className="mb-2 flex items-center gap-1.5 text-xs font-medium uppercase tracking-wider text-slate-400">
              <Clock className="h-3.5 w-3.5 text-sky-400" />
              Таймер сесій (Start / Stop)
            </div>

            {activeSession && (
              <div className="mb-3 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-sky-500/50 bg-sky-500/10 p-4">
                <div>
                  <div className="text-xs uppercase tracking-wider text-sky-300">Активна задача</div>
                  <div className="text-base font-semibold text-white">{activeTaskName}</div>
                </div>
                <div className="flex items-center gap-3">
                  <span className="rounded-lg bg-slate-950 px-3 py-1.5 font-mono text-lg font-bold tabular-nums text-sky-300">
                    {formatElapsed(activeSession.startedAt, nowMs)}
                  </span>
                  <button
                    type="button"
                    disabled={isSubmitting}
                    onClick={() => void handleStopTask()}
                    className="flex items-center gap-1.5 rounded-xl bg-rose-500 px-4 py-2 text-sm font-semibold text-white transition hover:bg-rose-400 disabled:opacity-50"
                  >
                    <Square className="h-4 w-4 fill-current" />
                    Стоп
                  </button>
                </div>
              </div>
            )}

            <div className="grid gap-2.5 sm:grid-cols-2">
              {timedTasks.map((task) => (
                <button
                  key={task.id}
                  type="button"
                  disabled={isSubmitting || !selectedBadge || activeSession !== null}
                  onClick={() => void handleStartTask(task)}
                  className="flex items-center justify-between rounded-xl border border-slate-700 bg-slate-950 px-4 py-3 text-left transition hover:border-sky-500/60 hover:bg-slate-800 disabled:cursor-not-allowed disabled:opacity-45"
                >
                  <div>
                    <div className="text-sm font-semibold text-white">{task.name}</div>
                    <div className="text-xs text-slate-400">{task.code}</div>
                  </div>
                  <span className="flex items-center gap-1 rounded-lg bg-sky-500/15 px-2.5 py-1 text-xs font-semibold text-sky-300">
                    <Play className="h-3.5 w-3.5 fill-current" />
                    Старт
                  </span>
                </button>
              ))}
            </div>
          </div>
        </section>
      </div>

      <aside className="space-y-6 lg:col-span-5">
        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5 shadow-lg">
          <div className="mb-4 flex items-center justify-between gap-2">
            <div>
              <div className="text-xs font-medium uppercase tracking-wider text-slate-400">
                Особистий KPI зміни
              </div>
              <h2 className="text-lg font-semibold text-white">
                {selectedEmployee ? selectedEmployee.fullName : "Оберіть робітника"}
              </h2>
            </div>
            {selectedSummary && (
              <span
                className={`rounded-xl px-3 py-1.5 text-lg font-bold tabular-nums ring-1 ${getMultiplierBadgeClass(selectedSummary.kpiMultiplier)}`}
              >
                {selectedSummary.kpiMultiplier.toFixed(2)}x
              </span>
            )}
          </div>

          {!selectedSummary ? (
            <div className="rounded-xl border border-dashed border-slate-700 bg-slate-950/60 p-6 text-center text-sm text-slate-400">
              За поточну зміну ще немає сканів або допоміжних задач для цього робітника.
            </div>
          ) : (
            <div className="grid grid-cols-2 gap-3">
              <div className="rounded-xl border border-slate-800 bg-slate-950 p-3.5">
                <div className="text-xs text-slate-400">Зароблено годин</div>
                <div className="mt-1 text-2xl font-bold tabular-nums text-emerald-400">
                  {selectedSummary.earnedHours.toFixed(2)}
                </div>
              </div>
              <div className="rounded-xl border border-slate-800 bg-slate-950 p-3.5">
                <div className="text-xs text-slate-400">Ефективність</div>
                <div className="mt-1 text-2xl font-bold tabular-nums text-white">
                  {(selectedSummary.shiftEfficiency * 100).toFixed(1)}%
                </div>
              </div>
              <div className="rounded-xl border border-slate-800 bg-slate-950 p-3.5">
                <div className="text-xs text-slate-400">Якість</div>
                <div className="mt-1 text-xl font-bold tabular-nums text-sky-300">
                  {(selectedSummary.qualityFactor * 100).toFixed(1)}%
                </div>
              </div>
              <div className="rounded-xl border border-slate-800 bg-slate-950 p-3.5">
                <div className="text-xs text-slate-400">Придатно / Брак</div>
                <div className="mt-1 text-xl font-bold tabular-nums text-white">
                  {selectedSummary.totalGoodQty.toFixed(0)} /{" "}
                  <span className="text-rose-400">{selectedSummary.totalDefectQty.toFixed(0)}</span>
                </div>
              </div>
              <div className="rounded-xl border border-slate-800 bg-slate-950 p-3.5">
                <div className="text-xs text-slate-400">Доп. (підтверджено)</div>
                <div className="mt-1 text-lg font-semibold tabular-nums text-emerald-300">
                  {(selectedSummary.approvedAuxiliaryHours * 60).toFixed(0)} хв
                </div>
              </div>
              <div className="rounded-xl border border-slate-800 bg-slate-950 p-3.5">
                <div className="text-xs text-slate-400">Доп. (на перевірці)</div>
                <div className="mt-1 text-lg font-semibold tabular-nums text-amber-300">
                  {(selectedSummary.pendingAuxiliaryHours * 60).toFixed(0)} хв
                </div>
              </div>
            </div>
          )}
        </section>

        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5 shadow-lg">
          <h3 className="mb-3 text-sm font-semibold text-white">Останні доп. задачі робітника</h3>
          {!selectedEmployee ? (
            <div className="text-sm text-slate-400">Немає вибраного робітника.</div>
          ) : (
            <div className="space-y-2">
              {auxiliaryLogs
                .filter((log) => log.employeeId === selectedEmployee.id)
                .slice(0, 6)
                .map((log) => {
                  const taskName =
                    auxiliaryTasks.find((task) => task.id === log.taskId)?.name ?? `#${log.taskId}`;
                  return (
                    <div
                      key={log.id}
                      className="flex items-center justify-between rounded-xl border border-slate-800 bg-slate-950 px-3 py-2.5 text-xs"
                    >
                      <div>
                        <div className="font-medium text-slate-200">{taskName}</div>
                        <div className="text-slate-500">
                          {AUX_STATUS_LABELS[log.status] ?? log.status}
                        </div>
                      </div>
                      <span className="font-semibold tabular-nums text-slate-300">
                        {log.durationMinutes.toFixed(1)} хв
                      </span>
                    </div>
                  );
                })}
              {auxiliaryLogs.filter((log) => log.employeeId === selectedEmployee.id).length === 0 && (
                <div className="text-xs text-slate-500">Записів за цю зміну ще немає.</div>
              )}
            </div>
          )}
        </section>
      </aside>
    </div>
  );
}
