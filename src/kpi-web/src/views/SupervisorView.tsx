import { type FormEvent, useCallback, useEffect, useMemo, useState } from "react";
import {
  Activity,
  AlertOctagon,
  Check,
  Printer,
  QrCode,
  RefreshCw,
  RotateCcw,
  ShieldAlert,
  Wrench,
  X
} from "lucide-react";
import { QRCodeSVG } from "qrcode.react";
import { ApiRequestError, kpiApi, setRolePin } from "../api/kpiApi";
import { QrLabelModal, type QrLabelTarget } from "../components/QrLabelModal";
import { RolePinGate } from "../components/RolePinGate";
import { ShiftAnalyticsPanel } from "../components/ShiftAnalyticsPanel";
import { TsplPrinterControls } from "../components/TsplPrinterControls";
import { useTsplPrinter } from "../hooks/useTsplPrinter";
import type {
  AuxiliaryTask,
  AuxiliaryWorkLog,
  Employee,
  FactoryProfile,
  Pallet,
  Product,
  RecentScanEvent,
  ReworkQueueItem,
  Shift,
  ShiftAnalyticsResponse,
  ShopDowntimeLog,
  WorkstationType
} from "../types/kpi";
import { buildEmployeeQrTarget, buildPalletQrTarget } from "../utils/qrTargets";
import { tsplPrinterClient } from "../utils/tsplPrinter";

const DOWNTIME_REASONS = [
  { code: "NO_MATERIAL", label: "Немає матеріалу" },
  { code: "EQUIPMENT_FAILURE", label: "Поломка обладнання" },
  { code: "POWER_OUTAGE", label: "Зникнення живлення" },
  { code: "CHANGEOVER", label: "Переналадка" }
] as const;

const DEFECT_REASON_LABELS: Record<string, string> = {
  MATERIAL: "Матеріал",
  EQUIPMENT: "Обладнання",
  ASSEMBLY: "Збірка",
  OTHER: "Інше"
};

const REVERSIBLE_EVENT_TYPES = new Set(["scan", "rescan", "partial_scan"]);

interface SupervisorViewProps {
  activeShift: Shift | null;
  pallets: Pallet[];
  products: Product[];
  workstationTypes: WorkstationType[];
  auxiliaryTasks: AuxiliaryTask[];
  auxiliaryLogs: AuxiliaryWorkLog[];
  refreshKey: number;
  isUnlocked: boolean;
  onUnlocked: () => void;
  onLocked: () => void;
  onRefresh: () => Promise<void>;
}

type SupervisorTab = "shift" | "pallets" | "analytics";
type QrCatalogTab = "pallets" | "employees";

export function SupervisorView({
  activeShift,
  pallets,
  products,
  workstationTypes,
  auxiliaryTasks,
  auxiliaryLogs,
  refreshKey,
  isUnlocked,
  onUnlocked,
  onLocked,
  onRefresh
}: SupervisorViewProps) {
  const [activeTab, setActiveTab] = useState<SupervisorTab>("shift");
  const [factoryProfile, setFactoryProfile] = useState<FactoryProfile | null>(null);
  const [employees, setEmployees] = useState<Employee[]>([]);
  const [analytics, setAnalytics] = useState<ShiftAnalyticsResponse | null>(null);
  const [isLoadingAnalytics, setIsLoadingAnalytics] = useState(false);

  const [downtimeLogs, setDowntimeLogs] = useState<ShopDowntimeLog[]>([]);
  const [downtimeWsId, setDowntimeWsId] = useState("");
  const [downtimeReasonCode, setDowntimeReasonCode] = useState<string>(DOWNTIME_REASONS[0].code);
  const [downtimeReasonText, setDowntimeReasonText] = useState("");

  const [reworkItems, setReworkItems] = useState<ReworkQueueItem[]>([]);
  const [recentScans, setRecentScans] = useState<RecentScanEvent[]>([]);
  const [reverseReasons, setReverseReasons] = useState<Record<number, string>>({});

  const [approverName, setApproverName] = useState("Майстер зміни");
  const [actionMessage, setActionMessage] = useState<{ tone: "ok" | "err"; text: string } | null>(null);
  const [isBusy, setIsBusy] = useState(false);

  const [palletQr, setPalletQr] = useState("");
  const [palletProductId, setPalletProductId] = useState<string>("");
  const [palletQty, setPalletQty] = useState("20");
  const [qrTab, setQrTab] = useState<QrCatalogTab>("pallets");
  const [qrSearch, setQrSearch] = useState("");
  const [qrTarget, setQrTarget] = useState<QrLabelTarget | null>(null);

  useEffect(() => {
    if (!palletProductId && products.length > 0) {
      setPalletProductId(String(products[0].id));
    }
  }, [products, palletProductId]);

  const handleAuthError = useCallback(
    (error: unknown): boolean => {
      if (error instanceof ApiRequestError && error.statusCode === 401) {
        setRolePin("supervisor", null);
        setEmployees([]);
        setAnalytics(null);
        setDowntimeLogs([]);
        setReworkItems([]);
        setRecentScans([]);
        onLocked();
        return true;
      }
      return false;
    },
    [onLocked]
  );

  const printer = useTsplPrinter({
    role: "supervisor",
    onAuthError: handleAuthError,
    onMessage: setActionMessage,
    setBusy: setIsBusy
  });

  const loadEmployees = useCallback(async () => {
    if (!isUnlocked) {
      return;
    }
    try {
      const data = await kpiApi.getSupervisorEmployees("supervisor");
      setEmployees(data);
    } catch (error) {
      handleAuthError(error);
    }
  }, [isUnlocked, handleAuthError]);

  const loadAnalytics = useCallback(async () => {
    if (!isUnlocked) {
      return;
    }
    setIsLoadingAnalytics(true);
    try {
      const data = await kpiApi.getShiftAnalytics("supervisor");
      setAnalytics(data);
    } catch (error) {
      handleAuthError(error);
    } finally {
      setIsLoadingAnalytics(false);
    }
  }, [isUnlocked, handleAuthError]);

  const loadFactoryProfile = useCallback(async () => {
    try {
      const data = await kpiApi.getFactoryProfile();
      setFactoryProfile(data);
    } catch {
      return;
    }
  }, []);

  const loadOperationalPanels = useCallback(
    async (profile: FactoryProfile | null) => {
      if (!isUnlocked || !profile) {
        return;
      }
      const tasks: Array<Promise<void>> = [];
      if (profile.enableShopDowntime) {
        tasks.push(
          kpiApi
            .getShiftDowntimeLogs("supervisor")
            .then(setDowntimeLogs)
            .catch((error) => {
              handleAuthError(error);
            })
        );
      }
      if (profile.enableRework) {
        tasks.push(
          kpiApi
            .getReworkQueue("pending", "supervisor")
            .then(setReworkItems)
            .catch((error) => {
              handleAuthError(error);
            })
        );
      }
      if (profile.enableScanReversal) {
        tasks.push(
          kpiApi
            .getRecentScans(20, "supervisor")
            .then(setRecentScans)
            .catch((error) => {
              handleAuthError(error);
            })
        );
      }
      await Promise.all(tasks);
    },
    [isUnlocked, handleAuthError]
  );

  useEffect(() => {
    if (!isUnlocked) {
      return;
    }
    void loadFactoryProfile();
  }, [isUnlocked, loadFactoryProfile]);

  useEffect(() => {
    if (!isUnlocked) {
      return;
    }
    if (activeTab === "shift" || activeTab === "pallets") {
      void loadEmployees();
    }
    if (activeTab === "shift" && factoryProfile) {
      void loadOperationalPanels(factoryProfile);
    }
  }, [isUnlocked, activeTab, refreshKey, factoryProfile, loadEmployees, loadOperationalPanels]);

  useEffect(() => {
    if (!isUnlocked || activeTab !== "analytics") {
      return;
    }
    void loadAnalytics();
  }, [isUnlocked, activeTab, refreshKey, loadAnalytics]);

  const pendingLogs = useMemo(
    () =>
      auxiliaryLogs
        .filter((log) => log.status === "pending_approval")
        .sort((left, right) => right.id - left.id),
    [auxiliaryLogs]
  );

  const employeeById = useMemo(() => {
    const map = new Map<number, Employee>();
    for (const emp of employees) {
      map.set(emp.id, emp);
    }
    return map;
  }, [employees]);

  const taskById = useMemo(() => {
    const map = new Map<number, AuxiliaryTask>();
    for (const task of auxiliaryTasks) {
      map.set(task.id, task);
    }
    return map;
  }, [auxiliaryTasks]);

  const productById = useMemo(() => {
    const map = new Map<number, Product>();
    for (const product of products) {
      map.set(product.id, product);
    }
    return map;
  }, [products]);

  const filteredPallets = useMemo(() => {
    const query = qrSearch.trim().toLowerCase();
    if (!query) {
      return [...pallets].sort((left, right) => right.id - left.id);
    }
    return pallets
      .filter((pallet) => pallet.qrCode.toLowerCase().includes(query))
      .sort((left, right) => right.id - left.id);
  }, [pallets, qrSearch]);

  const filteredEmployees = useMemo(() => {
    const query = qrSearch.trim().toLowerCase();
    if (!query) {
      return employees;
    }
    return employees.filter(
      (employee) =>
        employee.fullName.toLowerCase().includes(query) ||
        employee.badgeCode.toLowerCase().includes(query)
    );
  }, [employees, qrSearch]);

  const activeDowntimes = useMemo(
    () => downtimeLogs.filter((log) => log.status === "active" || !log.endedAt),
    [downtimeLogs]
  );

  const workstationById = useMemo(() => {
    const map = new Map<number, WorkstationType>();
    for (const ws of workstationTypes) {
      map.set(ws.id, ws);
    }
    return map;
  }, [workstationTypes]);

  const handleStartDowntime = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setIsBusy(true);
    setActionMessage(null);
    try {
      await kpiApi.startDowntime(
        {
          workstationTypeId: downtimeWsId ? Number(downtimeWsId) : null,
          reasonCode: downtimeReasonCode,
          reasonText: downtimeReasonText.trim(),
          startedBy: approverName.trim() || "Майстер зміни"
        },
        "supervisor"
      );
      setDowntimeReasonText("");
      setActionMessage({ tone: "ok", text: "Системний простій запущено." });
      await loadOperationalPanels(factoryProfile);
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Не вдалося запустити простій.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleStopDowntime = async (downtimeId: number) => {
    setIsBusy(true);
    setActionMessage(null);
    try {
      await kpiApi.stopDowntime(downtimeId, approverName.trim() || "Майстер зміни", "supervisor");
      setActionMessage({ tone: "ok", text: `Простій #${downtimeId} завершено.` });
      await loadOperationalPanels(factoryProfile);
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Не вдалося завершити простій.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleResolveRework = async (itemId: number, repaired: boolean) => {
    setIsBusy(true);
    setActionMessage(null);
    try {
      const result = await kpiApi.resolveReworkItem(
        itemId,
        repaired,
        approverName.trim() || "Майстер зміни",
        "supervisor"
      );
      if (!result.success) {
        setActionMessage({
          tone: "err",
          text: result.errorMessage ?? "Не вдалося закрити запис ремонту."
        });
      } else {
        setActionMessage({
          tone: "ok",
          text: repaired
            ? `Запис ремонту #${itemId} повернено в роботу.`
            : `Запис ремонту #${itemId} списано.`
        });
      }
      await loadOperationalPanels(factoryProfile);
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Не вдалося опрацювати ремонт.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleReverseScan = async (scan: RecentScanEvent) => {
    const reason = (reverseReasons[scan.id] ?? "").trim();
    if (!reason) {
      setActionMessage({ tone: "err", text: "Вкажіть причину сторнування скану." });
      return;
    }
    setIsBusy(true);
    setActionMessage(null);
    try {
      const result = await kpiApi.reverseScan(
        scan.id,
        reason,
        approverName.trim() || "Майстер зміни",
        "supervisor"
      );
      if (!result.success) {
        setActionMessage({
          tone: "err",
          text: result.errorMessage ?? "Не вдалося сторнувати скан."
        });
      } else {
        setReverseReasons((prev) => {
          const next = { ...prev };
          delete next[scan.id];
          return next;
        });
        setActionMessage({ tone: "ok", text: `Скан #${scan.id} сторновано.` });
      }
      await loadOperationalPanels(factoryProfile);
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Не вдалося сторнувати скан.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleDecision = async (logId: number, approve: boolean) => {
    setIsBusy(true);
    setActionMessage(null);
    try {
      await kpiApi.approveAuxiliary(logId, approverName.trim() || "Майстер зміни", approve, "supervisor");
      setActionMessage({
        tone: "ok",
        text: approve ? `Запис #${logId} підтверджено.` : `Запис #${logId} відхилено.`
      });
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Не вдалося оновити запис.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleNextShift = async () => {
    setIsBusy(true);
    setActionMessage(null);
    try {
      const nextShift = await kpiApi.switchToNextShift("supervisor");
      setActionMessage({ tone: "ok", text: `Запущено нову зміну: ${nextShift.name}` });
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Не вдалося перемкнути зміну.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleCreatePallet = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const productId = Number(palletProductId);
    const qty = Number(palletQty);
    if (!palletQr.trim() || !Number.isFinite(productId) || productId <= 0 || !Number.isFinite(qty) || qty <= 0) {
      setActionMessage({ tone: "err", text: "Заповніть QR-код, виріб та кількість > 0." });
      return;
    }

    setIsBusy(true);
    setActionMessage(null);
    try {
      const created = await kpiApi.createPallet(
        { qrCode: palletQr.trim(), productId, plannedQty: qty },
        "supervisor"
      );
      const target = buildPalletQrTarget(created, products);
      setQrTarget(target);
      setPalletQr("");
      setActionMessage({ tone: "ok", text: `Створено палету ${created.qrCode} (${created.plannedQty} шт.).` });
      if (printer.canAutoPrint) {
        await printer.printTarget(target);
      }
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Помилка створення палети.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  if (!isUnlocked) {
    return (
      <RolePinGate
        requiredRole="supervisor"
        title="Кабінет майстра"
        subtitle="Операційне керування зміною, підтвердження робіт та друк QR"
        isUnlocked={isUnlocked}
        onUnlocked={onUnlocked}
        onLocked={onLocked}
      />
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap gap-1 rounded-xl border border-slate-800 bg-slate-900 p-1">
          <button
            type="button"
            onClick={() => setActiveTab("shift")}
            className={`rounded-lg px-4 py-2 text-sm font-medium transition ${
              activeTab === "shift"
                ? "bg-sky-500 text-slate-950"
                : "text-slate-300 hover:bg-slate-800 hover:text-white"
            }`}
          >
            Операційна зміна {pendingLogs.length > 0 ? `(${pendingLogs.length})` : ""}
          </button>
          <button
            type="button"
            onClick={() => setActiveTab("pallets")}
            className={`rounded-lg px-4 py-2 text-sm font-medium transition ${
              activeTab === "pallets"
                ? "bg-sky-500 text-slate-950"
                : "text-slate-300 hover:bg-slate-800 hover:text-white"
            }`}
          >
            Палети та друк QR
          </button>
          <button
            type="button"
            onClick={() => setActiveTab("analytics")}
            className={`flex items-center gap-1.5 rounded-lg px-4 py-2 text-sm font-medium transition ${
              activeTab === "analytics"
                ? "bg-sky-500 text-slate-950"
                : "text-slate-300 hover:bg-slate-800 hover:text-white"
            }`}
          >
            <Activity className="h-4 w-4" />
            Стан зміни (ККД)
          </button>
        </div>

        <button
          type="button"
          disabled={isBusy}
          onClick={() => {
            void onRefresh();
          }}
          className="flex items-center gap-1.5 rounded-xl border border-slate-700 bg-slate-900 px-3.5 py-2 text-xs font-medium text-slate-200 hover:bg-slate-800 disabled:opacity-50"
        >
          <RefreshCw className="h-3.5 w-3.5" />
          Оновити
        </button>
      </div>

      {actionMessage && (
        <div
          className={`rounded-xl border px-4 py-3 text-sm ${
            actionMessage.tone === "ok"
              ? "border-emerald-500/40 bg-emerald-500/10 text-emerald-200"
              : "border-rose-500/40 bg-rose-500/10 text-rose-200"
          }`}
        >
          {actionMessage.text}
        </div>
      )}

      {activeTab === "shift" && (
        <div className="space-y-6">
          <section className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <div>
              <div className="text-xs uppercase tracking-wider text-slate-400">Активна зміна</div>
              <div className="mt-1 text-xl font-bold text-white">
                {activeShift ? activeShift.name : "Не визначено"}
              </div>
              <div className="mt-1 text-xs text-slate-400">
                Початок:{" "}
                {activeShift
                  ? new Date(activeShift.startedAt).toLocaleString("uk-UA")
                  : "—"}
              </div>
            </div>

            <button
              type="button"
              disabled={isBusy}
              onClick={() => void handleNextShift()}
              className="rounded-xl bg-amber-500 px-5 py-2.5 text-sm font-semibold text-slate-950 transition hover:bg-amber-400 disabled:opacity-50"
            >
              Перемкнути на наступну зміну
            </button>
          </section>

          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-center gap-2">
                <ShieldAlert className="h-5 w-5 text-amber-400" />
                <h2 className="text-lg font-semibold text-white">
                  Заявки на підтвердження доп. робіт ({pendingLogs.length})
                </h2>
              </div>
              <input
                type="text"
                value={approverName}
                onChange={(event) => setApproverName(event.target.value)}
                placeholder="Хто підтверджує"
                className="w-48 rounded-lg border border-slate-700 bg-slate-950 px-3 py-1.5 text-xs text-white"
              />
            </div>

            {pendingLogs.length === 0 ? (
              <div className="rounded-xl border border-dashed border-slate-800 bg-slate-950/60 py-8 text-center text-sm text-slate-400">
                Черга порожня — усі допоміжні задачі опрацьовано.
              </div>
            ) : (
              <div className="space-y-3">
                {pendingLogs.map((log) => {
                  const employee = employeeById.get(log.employeeId);
                  const task = taskById.get(log.taskId);
                  return (
                    <div
                      key={log.id}
                      className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-800 bg-slate-950 p-4"
                    >
                      <div>
                        <div className="font-semibold text-white">
                          {employee ? `${employee.fullName} (${employee.badgeCode})` : `Працівник #${log.employeeId}`}
                        </div>
                        <div className="mt-0.5 text-xs text-slate-400">
                          {task?.name ?? `Задача #${log.taskId}`} ·{" "}
                          <span className="font-semibold text-amber-300 tabular-nums">
                            {log.durationMinutes.toFixed(1)} хв
                          </span>
                        </div>
                      </div>

                      <div className="flex items-center gap-2">
                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() => void handleDecision(log.id, true)}
                          className="flex items-center gap-1 rounded-lg bg-emerald-500 px-3.5 py-2 text-xs font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
                        >
                          <Check className="h-3.5 w-3.5" />
                          Підтвердити
                        </button>
                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() => void handleDecision(log.id, false)}
                          className="flex items-center gap-1 rounded-lg border border-rose-500/40 bg-rose-500/10 px-3.5 py-2 text-xs font-semibold text-rose-200 hover:bg-rose-500/20 disabled:opacity-50"
                        >
                          <X className="h-3.5 w-3.5" />
                          Відхилити
                        </button>
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </section>

          {factoryProfile?.enableShopDowntime && (
            <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
              <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
                <div className="flex items-center gap-2">
                  <AlertOctagon className="h-5 w-5 text-amber-400" />
                  <h2 className="text-lg font-semibold text-white">
                    Системний простій (Andon){activeDowntimes.length > 0 ? ` (${activeDowntimes.length})` : ""}
                  </h2>
                </div>
                <span className="text-xs text-slate-400">
                  Усього за зміну: {downtimeLogs.length}
                </span>
              </div>

              {activeDowntimes.length > 0 && (
                <div className="mb-4 space-y-2.5">
                  {activeDowntimes.map((item) => {
                    const ws = item.workstationTypeId ? workstationById.get(item.workstationTypeId) : null;
                    const reasonLabel =
                      DOWNTIME_REASONS.find((entry) => entry.code === item.reasonCode)?.label ??
                      item.reasonCode;
                    return (
                      <div
                        key={item.id}
                        className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-amber-500/40 bg-amber-500/10 p-3.5"
                      >
                        <div>
                          <div className="text-sm font-semibold text-amber-100">
                            {ws ? `${ws.code} — ${ws.name}` : "Весь цех"} · {reasonLabel}
                          </div>
                          <div className="mt-0.5 text-xs text-amber-200/80">
                            {item.reasonText || "Без опису"} · з{" "}
                            {new Date(item.startedAt).toLocaleTimeString("uk-UA", {
                              hour: "2-digit",
                              minute: "2-digit"
                            })}
                          </div>
                        </div>
                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() => void handleStopDowntime(item.id)}
                          className="rounded-lg bg-emerald-500 px-3.5 py-2 text-xs font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
                        >
                          Завершити
                        </button>
                      </div>
                    );
                  })}
                </div>
              )}

              <form onSubmit={(event) => void handleStartDowntime(event)} className="grid gap-2.5 sm:grid-cols-4">
                <select
                  value={downtimeWsId}
                  onChange={(event) => setDowntimeWsId(event.target.value)}
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white"
                >
                  <option value="">Весь цех</option>
                  {workstationTypes
                    .filter((ws) => ws.isActive)
                    .map((ws) => (
                      <option key={ws.id} value={String(ws.id)}>
                        {ws.code} — {ws.name}
                      </option>
                    ))}
                </select>
                <select
                  value={downtimeReasonCode}
                  onChange={(event) => setDowntimeReasonCode(event.target.value)}
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white"
                >
                  {DOWNTIME_REASONS.map((reason) => (
                    <option key={reason.code} value={reason.code}>
                      {reason.label}
                    </option>
                  ))}
                </select>
                <input
                  type="text"
                  value={downtimeReasonText}
                  onChange={(event) => setDowntimeReasonText(event.target.value)}
                  placeholder="Короткий опис"
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white"
                />
                <button
                  type="submit"
                  disabled={isBusy}
                  className="rounded-xl bg-amber-500 px-4 py-2 text-sm font-semibold text-slate-950 hover:bg-amber-400 disabled:opacity-50"
                >
                  Почати простій
                </button>
              </form>
            </section>
          )}

          {factoryProfile?.enableRework && (
            <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
              <div className="mb-4 flex items-center gap-2">
                <Wrench className="h-5 w-5 text-sky-400" />
                <h2 className="text-lg font-semibold text-white">
                  Черга ремонту браку (Rework){reworkItems.length > 0 ? ` (${reworkItems.length})` : ""}
                </h2>
              </div>

              {reworkItems.length === 0 ? (
                <div className="rounded-xl border border-dashed border-slate-800 bg-slate-950/60 py-6 text-center text-sm text-slate-400">
                  У черзі ремонту немає активних позицій.
                </div>
              ) : (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-sm">
                    <thead className="bg-slate-950/60 text-xs uppercase tracking-wider text-slate-400">
                      <tr>
                        <th className="px-3 py-2.5">Палета</th>
                        <th className="px-3 py-2.5">Операція</th>
                        <th className="px-3 py-2.5 text-right">К-сть</th>
                        <th className="px-3 py-2.5">Причина</th>
                        <th className="px-3 py-2.5 text-right">Дія</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-800">
                      {reworkItems.map((item) => (
                        <tr key={item.id} className="hover:bg-slate-800/40">
                          <td className="px-3 py-2.5 font-mono font-semibold text-white">
                            {item.palletQrCode}
                          </td>
                          <td className="px-3 py-2.5 font-mono text-xs text-sky-300">
                            {item.operationCode}
                          </td>
                          <td className="px-3 py-2.5 text-right font-semibold tabular-nums text-amber-300">
                            {item.qty}
                          </td>
                          <td className="px-3 py-2.5 text-xs text-slate-300">
                            {item.defectReasonCode
                              ? DEFECT_REASON_LABELS[item.defectReasonCode] ?? item.defectReasonCode
                              : "—"}
                          </td>
                          <td className="px-3 py-2.5 text-right">
                            <div className="flex justify-end gap-2">
                              <button
                                type="button"
                                disabled={isBusy}
                                onClick={() => void handleResolveRework(item.id, true)}
                                className="rounded-lg bg-emerald-500 px-3 py-1.5 text-xs font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
                              >
                                Відремонтовано
                              </button>
                              <button
                                type="button"
                                disabled={isBusy}
                                onClick={() => void handleResolveRework(item.id, false)}
                                className="rounded-lg border border-rose-500/40 bg-rose-500/10 px-3 py-1.5 text-xs font-semibold text-rose-200 hover:bg-rose-500/20 disabled:opacity-50"
                              >
                                Списати
                              </button>
                            </div>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          )}

          {factoryProfile?.enableScanReversal && (
            <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
              <div className="mb-4 flex items-center gap-2">
                <RotateCcw className="h-5 w-5 text-rose-400" />
                <h2 className="text-lg font-semibold text-white">
                  Сторно помилкового скану ({recentScans.length})
                </h2>
              </div>

              {recentScans.length === 0 ? (
                <div className="rounded-xl border border-dashed border-slate-800 bg-slate-950/60 py-6 text-center text-sm text-slate-400">
                  Недавніх сканів за зміну ще немає.
                </div>
              ) : (
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-xs sm:text-sm">
                    <thead className="bg-slate-950/60 text-xs uppercase tracking-wider text-slate-400">
                      <tr>
                        <th className="px-3 py-2.5">Час</th>
                        <th className="px-3 py-2.5">Працівник</th>
                        <th className="px-3 py-2.5">Операція / Палета</th>
                        <th className="px-3 py-2.5 text-right">К-сть</th>
                        <th className="px-3 py-2.5">Тип</th>
                        <th className="px-3 py-2.5 text-right">Сторнування</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-800">
                      {recentScans.map((scan) => {
                        const canReverse =
                          !scan.isReversed &&
                          REVERSIBLE_EVENT_TYPES.has(scan.eventType.toLowerCase());
                        return (
                          <tr key={scan.id} className="hover:bg-slate-800/40">
                            <td className="px-3 py-2.5 font-mono text-xs text-slate-400">
                              {new Date(scan.scannedAt).toLocaleTimeString("uk-UA", {
                                hour: "2-digit",
                                minute: "2-digit",
                                second: "2-digit"
                              })}
                            </td>
                            <td className="px-3 py-2.5">
                              <div className="font-medium text-white">{scan.employeeName}</div>
                              <div className="font-mono text-[11px] text-slate-400">
                                {scan.badgeCode}
                              </div>
                            </td>
                            <td className="px-3 py-2.5">
                              <div className="font-mono text-xs text-sky-300">
                                {scan.operationCode}
                              </div>
                              <div className="font-mono text-xs text-slate-300">
                                {scan.palletQrCode}
                              </div>
                            </td>
                            <td className="px-3 py-2.5 text-right tabular-nums">
                              <span className="text-emerald-300">{scan.goodQty}</span>
                              {scan.defectQty > 0 && (
                                <span className="ml-1 text-rose-300">/ {scan.defectQty}</span>
                              )}
                            </td>
                            <td className="px-3 py-2.5">
                              {scan.isReversed ? (
                                <span className="rounded bg-slate-800 px-2 py-0.5 text-[11px] text-slate-400">
                                  Сторновано
                                </span>
                              ) : (
                                <span className="rounded bg-slate-800 px-2 py-0.5 font-mono text-[11px] text-slate-200">
                                  {scan.eventType}
                                </span>
                              )}
                            </td>
                            <td className="px-3 py-2.5 text-right">
                              {canReverse ? (
                                <div className="flex items-center justify-end gap-1.5">
                                  <input
                                    type="text"
                                    value={reverseReasons[scan.id] ?? ""}
                                    onChange={(event) =>
                                      setReverseReasons((prev) => ({
                                        ...prev,
                                        [scan.id]: event.target.value
                                      }))
                                    }
                                    placeholder="Причина"
                                    className="w-32 rounded-lg border border-slate-700 bg-slate-950 px-2 py-1 text-xs text-white"
                                  />
                                  <button
                                    type="button"
                                    disabled={isBusy}
                                    onClick={() => void handleReverseScan(scan)}
                                    className="rounded-lg border border-rose-500/40 bg-rose-500/15 px-2.5 py-1 text-xs font-semibold text-rose-200 hover:bg-rose-500/25 disabled:opacity-50"
                                  >
                                    Сторнувати
                                  </button>
                                </div>
                              ) : (
                                <span className="text-xs text-slate-500">—</span>
                              )}
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          )}
        </div>
      )}

      {activeTab === "pallets" && (
        <div className="space-y-6">
          <TsplPrinterControls
            labelSize={printer.labelSize}
            onChangeLabelSize={printer.setLabelSize}
            autoPrintOnCreate={printer.autoPrintOnCreate}
            onChangeAutoPrint={printer.setAutoPrintOnCreate}
            serverRfcommSupported={printer.serverRfcommSupported}
            serverBtEnabled={printer.serverBtEnabled}
            onChangeServerBtEnabled={printer.updateServerBtEnabled}
            serverBtMac={printer.serverBtMac}
            onChangeServerBtMac={printer.updateServerBtMac}
            printerState={printer.printerState}
            isBusy={isBusy}
            onTestServerBt={() => void printer.testServerBt("KPI TEST", "PLT-TEST-0001")}
            onConnectBle={() => void printer.connectBle()}
            onConnectSerial={() => void printer.connectSerial()}
            onDisconnectPrinter={() => void printer.disconnectPrinter()}
          />

          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <h2 className="mb-4 text-lg font-semibold text-white">Створити нову палету</h2>
            <form onSubmit={(event) => void handleCreatePallet(event)} className="grid gap-3 sm:grid-cols-4">
              <input
                type="text"
                value={palletQr}
                onChange={(event) => setPalletQr(event.target.value)}
                placeholder="PLT-GPU-0050"
                className="rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm font-mono text-white"
              />
              <select
                value={palletProductId}
                onChange={(event) => setPalletProductId(event.target.value)}
                className="rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm text-white"
              >
                {products.map((product) => (
                  <option key={product.id} value={String(product.id)}>
                    {product.sku} — {product.name}
                  </option>
                ))}
              </select>
              <input
                type="number"
                min="1"
                step="1"
                value={palletQty}
                onChange={(event) => setPalletQty(event.target.value)}
                placeholder="Кількість"
                className="rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm tabular-nums text-white"
              />
              <button
                type="submit"
                disabled={isBusy}
                className="rounded-xl bg-emerald-500 px-4 py-2.5 text-sm font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
              >
                Створити та показати QR
              </button>
            </form>
          </section>

          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-center gap-2">
                <QrCode className="h-5 w-5 text-emerald-400" />
                <div className="flex gap-1 rounded-lg border border-slate-800 bg-slate-950 p-1 text-xs">
                  <button
                    type="button"
                    onClick={() => setQrTab("pallets")}
                    className={`rounded-md px-3 py-1.5 font-medium ${
                      qrTab === "pallets" ? "bg-sky-500 text-slate-950" : "text-slate-300"
                    }`}
                  >
                    Палети ({pallets.length})
                  </button>
                  <button
                    type="button"
                    onClick={() => setQrTab("employees")}
                    className={`rounded-md px-3 py-1.5 font-medium ${
                      qrTab === "employees" ? "bg-sky-500 text-slate-950" : "text-slate-300"
                    }`}
                  >
                    Бейджі ({employees.length})
                  </button>
                </div>
              </div>

              <input
                type="text"
                value={qrSearch}
                onChange={(event) => setQrSearch(event.target.value)}
                placeholder="Пошук..."
                className="w-56 rounded-lg border border-slate-700 bg-slate-950 px-3 py-1.5 text-xs text-white"
              />
            </div>

            {qrTab === "pallets" ? (
              <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                {filteredPallets.slice(0, 36).map((pallet) => {
                  const product = productById.get(pallet.productId);
                  const target = buildPalletQrTarget(pallet, products);
                  return (
                    <div
                      key={pallet.id}
                      className="flex items-center justify-between gap-3 rounded-xl border border-slate-800 bg-slate-950 p-3.5"
                    >
                      <div className="min-w-0">
                        <div className="truncate font-mono text-sm font-semibold text-white">
                          {pallet.qrCode}
                        </div>
                        <div className="truncate text-xs text-slate-400">
                          {product?.sku ?? `#${pallet.productId}`} ·{" "}
                          {pallet.availableQty ?? pallet.plannedQty}/{pallet.plannedQty} шт
                        </div>
                        <div className="mt-1 text-[11px] uppercase text-sky-300">{pallet.status}</div>
                      </div>
                      <button
                        type="button"
                        onClick={() => setQrTarget(target)}
                        className="flex shrink-0 items-center gap-1 rounded-lg bg-slate-800 px-3 py-2 text-xs font-medium text-white hover:bg-slate-700"
                      >
                        <Printer className="h-3.5 w-3.5" />
                        QR
                      </button>
                    </div>
                  );
                })}
              </div>
            ) : (
              <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                {filteredEmployees.map((employee) => {
                  const target = buildEmployeeQrTarget(employee);
                  return (
                    <div
                      key={employee.id}
                      className="flex items-center justify-between gap-3 rounded-xl border border-slate-800 bg-slate-950 p-3.5"
                    >
                      <div className="flex min-w-0 items-center gap-3">
                        <div className="shrink-0 rounded-md bg-white p-1">
                          <QRCodeSVG value={target.qrPayload} size={38} level="L" />
                        </div>
                        <div className="min-w-0">
                          <div className="truncate text-sm font-semibold text-white">
                            {employee.fullName}
                          </div>
                          <div className="truncate font-mono text-xs text-emerald-300">
                            {employee.badgeCode}
                          </div>
                        </div>
                      </div>
                      <button
                        type="button"
                        onClick={() => setQrTarget(target)}
                        className="flex shrink-0 items-center gap-1 rounded-lg bg-slate-800 px-3 py-2 text-xs font-medium text-white hover:bg-slate-700"
                      >
                        <Printer className="h-3.5 w-3.5" />
                        QR
                      </button>
                    </div>
                  );
                })}
              </div>
            )}
          </section>
        </div>
      )}

      {activeTab === "analytics" && (
        <ShiftAnalyticsPanel
          analytics={analytics}
          isLoading={isLoadingAnalytics}
          showRevenue={false}
        />
      )}

      {qrTarget && (
        <QrLabelModal
          target={qrTarget}
          labelSize={printer.labelSize}
          printerConnected={printer.printerState.connected}
          serverBtEnabled={printer.serverRfcommSupported && printer.serverBtEnabled}
          serverBtMac={printer.serverBtMac}
          isBusy={isBusy}
          onClose={() => setQrTarget(null)}
          onPrintTspl={(tspl) => tsplPrinterClient.printRawTspl(tspl)}
          onPrintServerBt={(tspl) => printer.sendTsplServerBt(tspl, qrTarget.title)}
        />
      )}
    </div>
  );
}
