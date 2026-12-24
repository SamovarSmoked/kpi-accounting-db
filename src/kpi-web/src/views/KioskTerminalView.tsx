import { type FormEvent, useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  AlertTriangle,
  CheckCircle2,
  Clock,
  LogIn,
  LogOut,
  Minus,
  Play,
  Plus,
  QrCode,
  Settings,
  Square,
  Wrench,
  X,
  Zap
} from "lucide-react";
import { ApiRequestError, kpiApi } from "../api/kpiApi";
import type {
  AppRoute,
  AuxiliaryTask,
  AuxiliaryWorkLog,
  Employee,
  EmployeePayrollRowDto,
  FactoryProfile,
  HubConnectionState,
  Operation,
  Shift,
  ShopDowntimeLog,
  WorkstationType
} from "../types/kpi";
import {
  humanizeScanError,
  isWorkerQrCode,
  normalizeScannerInput,
  playFeedbackTone
} from "../utils/scannerInput";

const KIOSK_OPERATION_STORAGE_KEY = "kpi.kioskLockedOperation";
const KIOSK_WORKSTATION_STORAGE_KEY = "kpi.kioskWorkstationTypeId";
const KIOSK_RESET_STORAGE_KEY = "kpi.kioskResetAfterScan";
const INACTIVITY_TIMEOUT_MS = 30000;
const FLASH_SUCCESS_MS = 2400;
const FLASH_ERROR_MS = 3400;

const DEFECT_REASON_OPTIONS = [
  { code: "MATERIAL", label: "Матеріал" },
  { code: "EQUIPMENT", label: "Обладнання" },
  { code: "ASSEMBLY", label: "Збірка" },
  { code: "OTHER", label: "Інше" }
] as const;

const DOWNTIME_REASON_LABELS: Record<string, string> = {
  NO_MATERIAL: "Немає матеріалу",
  EQUIPMENT_FAILURE: "Поломка обладнання",
  POWER_OUTAGE: "Зникнення живлення",
  CHANGEOVER: "Переналадка"
};

interface KioskTerminalViewProps {
  activeShift: Shift | null;
  connectionState: HubConnectionState;
  operations: Operation[];
  workstationTypes: WorkstationType[];
  auxiliaryTasks: AuxiliaryTask[];
  auxiliaryLogs: AuxiliaryWorkLog[];
  employeeSummaries: EmployeePayrollRowDto[];
  refreshKey?: number;
  onRefresh: () => Promise<void>;
  onNavigate: (route: AppRoute) => void;
}

interface FlashOverlayState {
  tone: "success" | "error";
  title: string;
  detail: string;
}

function readStorage(key: string): string {
  try {
    return window.localStorage.getItem(key) ?? "";
  } catch {
    return "";
  }
}

function writeStorage(key: string, value: string | null): void {
  try {
    if (value === null || value === "") {
      window.localStorage.removeItem(key);
    } else {
      window.localStorage.setItem(key, value);
    }
  } catch {
    return;
  }
}

function formatElapsed(startedAt: string, nowMs: number): string {
  const diffSeconds = Math.max(0, Math.floor((nowMs - new Date(startedAt).getTime()) / 1000));
  const hours = Math.floor(diffSeconds / 3600);
  const minutes = Math.floor((diffSeconds % 3600) / 60);
  const seconds = diffSeconds % 60;
  const pad = (value: number) => String(value).padStart(2, "0");
  return `${pad(hours)}:${pad(minutes)}:${pad(seconds)}`;
}

export function KioskTerminalView({
  activeShift,
  connectionState,
  operations,
  workstationTypes,
  auxiliaryTasks,
  auxiliaryLogs,
  employeeSummaries,
  refreshKey = 0,
  onRefresh,
  onNavigate
}: KioskTerminalViewProps) {
  const activeOperations = useMemo(
    () => operations.filter((operation) => operation.isActive),
    [operations]
  );

  const [workstationTypeId, setWorkstationTypeId] = useState<string>(() =>
    readStorage(KIOSK_WORKSTATION_STORAGE_KEY)
  );
  const [selectedOperationCode, setSelectedOperationCode] = useState<string>(() =>
    readStorage(KIOSK_OPERATION_STORAGE_KEY)
  );
  const [resetAfterScan, setResetAfterScan] = useState<boolean>(() => {
    const saved = readStorage(KIOSK_RESET_STORAGE_KEY);
    return saved === "" ? true : saved === "true";
  });

  const [factoryProfile, setFactoryProfile] = useState<FactoryProfile | null>(null);
  const [activeDowntimes, setActiveDowntimes] = useState<ShopDowntimeLog[]>([]);
  const [authorizedEmployee, setAuthorizedEmployee] = useState<Employee | null>(null);
  const [authorizedToken, setAuthorizedToken] = useState("");
  const [scanInput, setScanInput] = useState("");
  const [defectQty, setDefectQty] = useState(0);
  const [defectReasonCode, setDefectReasonCode] = useState("");
  const [defectModalError, setDefectModalError] = useState<string | null>(null);
  const [partialGoodQtyInput, setPartialGoodQtyInput] = useState("");
  const [attendanceFeedback, setAttendanceFeedback] = useState<{ tone: "ok" | "err"; text: string } | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [flash, setFlash] = useState<FlashOverlayState | null>(null);
  const [statusNotice, setStatusNotice] = useState<string | null>(null);

  const [showDefectModal, setShowDefectModal] = useState(false);
  const [showAuxModal, setShowAuxModal] = useState(false);
  const [showSettingsModal, setShowSettingsModal] = useState(false);
  const [settingsPin, setSettingsPin] = useState("");
  const [settingsUnlocked, setSettingsUnlocked] = useState(false);
  const [settingsError, setSettingsError] = useState<string | null>(null);
  const [isCheckingPin, setIsCheckingPin] = useState(false);

  const [secondsLeft, setSecondsLeft] = useState(INACTIVITY_TIMEOUT_MS / 1000);
  const [activityTick, setActivityTick] = useState(0);
  const [nowMs, setNowMs] = useState(() => Date.now());

  const scanInputRef = useRef<HTMLInputElement | null>(null);
  const flashTimerRef = useRef<number | null>(null);
  const focusTimerRef = useRef<number | null>(null);
  const wedgeBufferRef = useRef("");
  const wedgeLastKeyMsRef = useRef(0);
  const submitCodeRef = useRef<(rawValue: string) => Promise<void>>(async () => undefined);

  const visibleOperations = useMemo(() => {
    if (!workstationTypeId) {
      return activeOperations;
    }
    const targetId = Number(workstationTypeId);
    return activeOperations.filter((operation) => operation.workstationTypeId === targetId);
  }, [activeOperations, workstationTypeId]);

  useEffect(() => {
    if (visibleOperations.length === 0) {
      return;
    }
    if (!visibleOperations.some((operation) => operation.code === selectedOperationCode)) {
      const nextCode = visibleOperations[0].code;
      setSelectedOperationCode(nextCode);
      writeStorage(KIOSK_OPERATION_STORAGE_KEY, nextCode);
    }
  }, [visibleOperations, selectedOperationCode]);

  const selectedOperation = useMemo(
    () => activeOperations.find((operation) => operation.code === selectedOperationCode) ?? null,
    [activeOperations, selectedOperationCode]
  );

  const focusScanInput = useCallback(() => {
    if (focusTimerRef.current !== null) {
      window.clearTimeout(focusTimerRef.current);
    }
    focusTimerRef.current = window.setTimeout(() => {
      focusTimerRef.current = null;
      if (!showSettingsModal && !showDefectModal && !showAuxModal) {
        scanInputRef.current?.focus();
      }
    }, 0);
  }, [showSettingsModal, showDefectModal, showAuxModal]);

  useEffect(() => {
    let active = true;
    void kpiApi
      .getFactoryProfile()
      .then((profile) => {
        if (active) {
          setFactoryProfile(profile);
        }
      })
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    let active = true;
    void kpiApi
      .getActiveDowntime()
      .then((logs) => {
        if (active) {
          setActiveDowntimes(logs);
        }
      })
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, [refreshKey]);

  const clearAuthorization = useCallback(() => {
    setAuthorizedEmployee(null);
    setAuthorizedToken("");
    setDefectQty(0);
    setDefectReasonCode("");
    setDefectModalError(null);
    setPartialGoodQtyInput("");
    setAttendanceFeedback(null);
    setShowDefectModal(false);
    setShowAuxModal(false);
    setSecondsLeft(INACTIVITY_TIMEOUT_MS / 1000);
  }, []);

  const bumpActivity = useCallback(() => {
    setActivityTick((previous) => previous + 1);
    setSecondsLeft(INACTIVITY_TIMEOUT_MS / 1000);
  }, []);

  const showFlash = useCallback(
    (state: FlashOverlayState) => {
      if (flashTimerRef.current !== null) {
        window.clearTimeout(flashTimerRef.current);
      }
      setFlash(state);
      if (state.tone === "error") {
        setStatusNotice(`${state.title} — ${state.detail}`);
      }
      playFeedbackTone(state.tone);
      const duration = state.tone === "success" ? FLASH_SUCCESS_MS : FLASH_ERROR_MS;
      flashTimerRef.current = window.setTimeout(() => {
        flashTimerRef.current = null;
        setFlash(null);
        focusScanInput();
      }, duration);
    },
    [focusScanInput]
  );

  useEffect(() => {
    return () => {
      if (flashTimerRef.current !== null) {
        window.clearTimeout(flashTimerRef.current);
      }
      if (focusTimerRef.current !== null) {
        window.clearTimeout(focusTimerRef.current);
      }
    };
  }, []);

  useEffect(() => {
    if (!authorizedEmployee) {
      return;
    }

    const startedAt = Date.now();
    const interval = window.setInterval(() => {
      const elapsed = Date.now() - startedAt;
      const remaining = Math.max(0, Math.ceil((INACTIVITY_TIMEOUT_MS - elapsed) / 1000));
      setSecondsLeft(remaining);
      if (elapsed >= INACTIVITY_TIMEOUT_MS) {
        window.clearInterval(interval);
        clearAuthorization();
        setStatusNotice("Сесію завершено через 30 секунд без дії. Відскануйте бейдж.");
        focusScanInput();
      }
    }, 500);

    return () => window.clearInterval(interval);
  }, [authorizedEmployee, activityTick, clearAuthorization, focusScanInput]);

  const activeSession = useMemo(() => {
    if (!authorizedEmployee) {
      return null;
    }
    return (
      auxiliaryLogs.find(
        (log) => log.employeeId === authorizedEmployee.id && log.status === "in_progress"
      ) ?? null
    );
  }, [auxiliaryLogs, authorizedEmployee]);

  useEffect(() => {
    if (!activeSession) {
      return;
    }
    const timer = window.setInterval(() => setNowMs(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, [activeSession]);

  const activeTaskName = useMemo(() => {
    if (!activeSession) {
      return "";
    }
    return auxiliaryTasks.find((task) => task.id === activeSession.taskId)?.name ?? "Доп. робота";
  }, [activeSession, auxiliaryTasks]);

  const selectedSummary = useMemo(() => {
    if (!authorizedEmployee) {
      return null;
    }
    return (
      employeeSummaries.find((row) => row.employeeId === authorizedEmployee.id)?.summary ?? null
    );
  }, [employeeSummaries, authorizedEmployee]);

  const microTasks = useMemo(
    () => auxiliaryTasks.filter((task) => task.isActive && task.isMicroTask),
    [auxiliaryTasks]
  );
  const timedTasks = useMemo(
    () => auxiliaryTasks.filter((task) => task.isActive && !task.isMicroTask),
    [auxiliaryTasks]
  );

  const processScannedCode = useCallback(
    async (rawInput: string) => {
      if (isSubmitting) {
        return;
      }

      const normalized = normalizeScannerInput(rawInput);
      setScanInput("");
      setStatusNotice(null);

      if (!normalized) {
        showFlash({
          tone: "error",
          title: "ПОРОЖНІЙ КОД",
          detail: "Піднесіть QR-бейдж або палету до сканера."
        });
        return;
      }

      if (isWorkerQrCode(normalized)) {
        setIsSubmitting(true);
        try {
          const resolved = await kpiApi.resolveEmployee(normalized);
          setAuthorizedEmployee(resolved);
          setAuthorizedToken(normalized);
          setDefectQty(0);
          setDefectReasonCode("");
          setDefectModalError(null);
          setPartialGoodQtyInput("");
          setAttendanceFeedback(null);
          bumpActivity();
          playFeedbackTone("badge");
        } catch (error) {
          clearAuthorization();
          const detail =
            error instanceof ApiRequestError
              ? error.message
              : "Зверніться до майстра, щоб перевірити QR-бейдж.";
          showFlash({
            tone: "error",
            title: "БЕЙДЖ НЕ РОЗПІЗНАНО",
            detail
          });
        } finally {
          setIsSubmitting(false);
          focusScanInput();
        }
        return;
      }

      if (!authorizedEmployee || !authorizedToken) {
        showFlash({
          tone: "error",
          title: "СПОЧАТКУ ВІДСКАНУЙТЕ БЕЙДЖ",
          detail: "Піднесіть ваш персональний QR-бейдж до сканера."
        });
        return;
      }

      if (!selectedOperationCode) {
        showFlash({
          tone: "error",
          title: "СТАНЦІЯ НЕ НАЛАШТОВАНА",
          detail: "Покличте майстра, щоб вибрати робочу операцію."
        });
        return;
      }

      if (factoryProfile?.requireDefectReason && defectQty > 0 && !defectReasonCode) {
        setDefectModalError("Оберіть причину браку перед скануванням.");
        setShowDefectModal(true);
        showFlash({
          tone: "error",
          title: "ОБЕРІТЬ ПРИЧИНУ БРАКУ",
          detail: "Вкажіть одну з 4 причин браку перед підтвердженням скану."
        });
        return;
      }

      let parsedPartialGoodQty: number | undefined;
      if (factoryProfile?.allowPartialPalletScans && partialGoodQtyInput.trim() !== "") {
        const candidate = Number(partialGoodQtyInput.trim());
        if (!Number.isFinite(candidate) || candidate <= 0) {
          showFlash({
            tone: "error",
            title: "ПЕРЕВІРТЕ КІЛЬКІСТЬ",
            detail: "Часткова кількість годних має бути числом більше 0."
          });
          return;
        }
        parsedPartialGoodQty = candidate;
      }

      bumpActivity();
      setIsSubmitting(true);
      try {
        const outcome = await kpiApi.submitScan({
          badgeCode: authorizedToken,
          operationCode: selectedOperationCode,
          palletQrCode: normalized,
          defectQty,
          ...(parsedPartialGoodQty !== undefined ? { goodQty: parsedPartialGoodQty } : {}),
          ...(defectQty > 0 && defectReasonCode ? { defectReasonCode } : {})
        });
        const goodQty = outcome.updatedStats?.goodQty ?? 0;
        const addedDefect = defectQty > 0 ? ` · Брак: ${defectQty} шт` : "";
        showFlash({
          tone: "success",
          title: "ЗАРАХОВАНО!",
          detail: `${authorizedEmployee.fullName} · За зміну: ${goodQty.toFixed(0)} шт${addedDefect}`
        });
        setDefectQty(0);
        setDefectReasonCode("");
        setDefectModalError(null);
        setPartialGoodQtyInput("");
        if (resetAfterScan) {
          clearAuthorization();
        }
        await onRefresh();
      } catch (error) {
        if (error instanceof ApiRequestError) {
          const friendly = humanizeScanError(error.errorCode, error.message);
          showFlash({ tone: "error", title: friendly.title, detail: friendly.detail });
        } else {
          showFlash({
            tone: "error",
            title: "НЕМАЄ ЗВ'ЯЗКУ",
            detail: "Не вдалося зберегти скан. Спробуйте ще раз або покличте майстра."
          });
        }
      } finally {
        setIsSubmitting(false);
        focusScanInput();
      }
    },
    [
      isSubmitting,
      authorizedEmployee,
      authorizedToken,
      selectedOperationCode,
      defectQty,
      defectReasonCode,
      partialGoodQtyInput,
      factoryProfile,
      resetAfterScan,
      bumpActivity,
      clearAuthorization,
      showFlash,
      focusScanInput,
      onRefresh
    ]
  );

  useEffect(() => {
    submitCodeRef.current = processScannedCode;
  }, [processScannedCode]);

  useEffect(() => {
    const handleGlobalKeyDown = (event: KeyboardEvent) => {
      if (showSettingsModal || showDefectModal || showAuxModal) {
        return;
      }

      const target = event.target as HTMLElement | null;
      const isScanFieldFocused = target === scanInputRef.current;
      const isEditableOther =
        target !== null &&
        !isScanFieldFocused &&
        (target.tagName === "INPUT" || target.tagName === "TEXTAREA" || target.tagName === "SELECT");
      if (isEditableOther || isScanFieldFocused) {
        return;
      }

      if (event.ctrlKey || event.altKey || event.metaKey) {
        return;
      }

      const now = Date.now();
      if (now - wedgeLastKeyMsRef.current > 600) {
        wedgeBufferRef.current = "";
      }
      wedgeLastKeyMsRef.current = now;

      if (event.key === "Enter") {
        const buffered = wedgeBufferRef.current;
        wedgeBufferRef.current = "";
        if (buffered.trim().length > 0) {
          event.preventDefault();
          void submitCodeRef.current(buffered);
        }
        return;
      }

      if (event.key.length === 1) {
        wedgeBufferRef.current += event.key;
      }
    };

    window.addEventListener("keydown", handleGlobalKeyDown);
    return () => window.removeEventListener("keydown", handleGlobalKeyDown);
  }, [showSettingsModal, showDefectModal, showAuxModal]);

  const handleFormSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const submittedValue = scanInputRef.current?.value || scanInput;
    void processScannedCode(submittedValue);
  };

  const handleMicroTask = async (task: AuxiliaryTask) => {
    if (!authorizedToken || isSubmitting) {
      return;
    }
    bumpActivity();
    setIsSubmitting(true);
    try {
      const log = await kpiApi.recordMicroTask(authorizedToken, task.code);
      setShowAuxModal(false);
      showFlash({
        tone: "success",
        title: "ЗАПИСАНО!",
        detail: `${task.name} · +${log.durationMinutes.toFixed(0)} хв`
      });
      await onRefresh();
    } catch (error) {
      const message = error instanceof ApiRequestError ? error.message : "Не вдалося записати роботу.";
      showFlash({ tone: "error", title: "ПОМИЛКА", detail: message });
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleStartTask = async (task: AuxiliaryTask) => {
    if (!authorizedToken || isSubmitting) {
      return;
    }
    bumpActivity();
    setIsSubmitting(true);
    try {
      await kpiApi.startAuxiliary(authorizedToken, task.code);
      setNowMs(Date.now());
      playFeedbackTone("badge");
      await onRefresh();
    } catch (error) {
      const message = error instanceof ApiRequestError ? error.message : "Не вдалося запустити таймер.";
      showFlash({ tone: "error", title: "ПОМИЛКА", detail: message });
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleStopTask = async () => {
    if (!authorizedToken || isSubmitting) {
      return;
    }
    bumpActivity();
    setIsSubmitting(true);
    try {
      const completed = await kpiApi.stopAuxiliary(authorizedToken);
      setShowAuxModal(false);
      showFlash({
        tone: "success",
        title: "ЗУПИНЕНО!",
        detail: `Зараховано ${completed.durationMinutes.toFixed(1)} хв`
      });
      await onRefresh();
    } catch (error) {
      const message = error instanceof ApiRequestError ? error.message : "Не вдалося зупинити таймер.";
      showFlash({ tone: "error", title: "ПОМИЛКА", detail: message });
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleCheckIn = async () => {
    if (!authorizedToken || isSubmitting) {
      return;
    }
    bumpActivity();
    setIsSubmitting(true);
    setAttendanceFeedback(null);
    try {
      const record = await kpiApi.checkInEmployee(authorizedToken);
      const timeLabel = new Date(record.checkedInAt).toLocaleTimeString("uk-UA", {
        hour: "2-digit",
        minute: "2-digit"
      });
      setAttendanceFeedback({ tone: "ok", text: `Check-in зафіксовано о ${timeLabel}` });
      playFeedbackTone("badge");
    } catch (error) {
      const message = error instanceof ApiRequestError ? error.message : "Не вдалося виконати Check-in.";
      setAttendanceFeedback({ tone: "err", text: message });
      playFeedbackTone("error");
    } finally {
      setIsSubmitting(false);
      focusScanInput();
    }
  };

  const handleCheckOut = async () => {
    if (!authorizedToken || isSubmitting) {
      return;
    }
    bumpActivity();
    setIsSubmitting(true);
    setAttendanceFeedback(null);
    try {
      const record = await kpiApi.checkOutEmployee(authorizedToken);
      const timeLabel = record.checkedOutAt
        ? new Date(record.checkedOutAt).toLocaleTimeString("uk-UA", {
            hour: "2-digit",
            minute: "2-digit"
          })
        : "";
      setAttendanceFeedback({
        tone: "ok",
        text: timeLabel ? `Check-out зафіксовано о ${timeLabel}` : "Check-out зафіксовано"
      });
      playFeedbackTone("badge");
    } catch (error) {
      const message = error instanceof ApiRequestError ? error.message : "Не вдалося виконати Check-out.";
      setAttendanceFeedback({ tone: "err", text: message });
      playFeedbackTone("error");
    } finally {
      setIsSubmitting(false);
      focusScanInput();
    }
  };

  const handleOpenSettings = () => {
    setSettingsPin("");
    setSettingsError(null);
    setSettingsUnlocked(false);
    setShowSettingsModal(true);
  };

  const handleVerifySettingsPin = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmed = settingsPin.trim();
    if (!trimmed) {
      setSettingsError("Введіть PIN майстра.");
      return;
    }
    setIsCheckingPin(true);
    setSettingsError(null);
    try {
      await kpiApi.verifyRolePin(trimmed, "supervisor");
      setSettingsUnlocked(true);
    } catch (error) {
      if (error instanceof ApiRequestError) {
        setSettingsError(error.message);
      } else {
        setSettingsError("Помилка перевірки PIN.");
      }
    } finally {
      setIsCheckingPin(false);
    }
  };

  const handleChangeWorkstation = (nextId: string) => {
    setWorkstationTypeId(nextId);
    writeStorage(KIOSK_WORKSTATION_STORAGE_KEY, nextId);
  };

  const handleChangeOperation = (nextCode: string) => {
    setSelectedOperationCode(nextCode);
    writeStorage(KIOSK_OPERATION_STORAGE_KEY, nextCode);
  };

  const handleToggleReset = (checked: boolean) => {
    setResetAfterScan(checked);
    writeStorage(KIOSK_RESET_STORAGE_KEY, String(checked));
  };

  const timeoutWidthPct = Math.min(100, (secondsLeft / (INACTIVITY_TIMEOUT_MS / 1000)) * 100);
  const connectionDotClass =
    connectionState === "connected"
      ? "bg-emerald-400"
      : connectionState === "reconnecting"
        ? "bg-amber-400 animate-pulse"
        : "bg-rose-500";

  return (
    <div className="relative flex min-h-screen flex-col bg-slate-950 text-slate-100">
      <div className="flex items-center justify-between border-b border-slate-800/80 bg-slate-900/80 px-5 py-3">
        <div className="flex items-center gap-3">
          <span className={`h-2.5 w-2.5 rounded-full ${connectionDotClass}`} />
          <div className="text-sm font-semibold text-white">
            {selectedOperation ? selectedOperation.name : "Станція не налаштована"}
          </div>
          {selectedOperation?.workstationTypeName && (
            <span className="hidden rounded-md bg-slate-800 px-2 py-0.5 text-xs text-slate-300 sm:inline">
              {selectedOperation.workstationTypeName}
            </span>
          )}
        </div>

        <div className="flex items-center gap-3">
          {activeShift && (
            <span className="hidden text-xs text-slate-400 sm:inline">{activeShift.name}</span>
          )}
          <button
            type="button"
            onClick={handleOpenSettings}
            aria-label="Налаштування станції"
            className="flex items-center gap-1.5 rounded-lg border border-slate-800 bg-slate-950 px-3 py-1.5 text-xs text-slate-400 transition hover:border-slate-700 hover:text-white"
          >
            <Settings className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">Налаштування</span>
          </button>
        </div>
      </div>

      {activeDowntimes.length > 0 && (
        <div className="border-b border-amber-500/40 bg-amber-500/15 px-5 py-2.5">
          <div className="mx-auto flex max-w-4xl flex-wrap items-center gap-3 text-sm text-amber-100">
            <AlertTriangle className="h-5 w-5 shrink-0 text-amber-300" />
            <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
              {activeDowntimes.map((item) => {
                const ws = item.workstationTypeId
                  ? workstationTypes.find((w) => w.id === item.workstationTypeId)?.name
                  : null;
                const reasonLabel = DOWNTIME_REASON_LABELS[item.reasonCode] ?? item.reasonCode;
                return (
                  <span key={item.id} className="font-medium">
                    Простій ({ws ?? "Весь цех"}): {reasonLabel}
                    {item.reasonText ? ` — ${item.reasonText}` : ""}
                  </span>
                );
              })}
            </div>
          </div>
        </div>
      )}

      <main className="mx-auto flex w-full max-w-4xl flex-1 flex-col justify-center px-4 py-8 sm:px-6">
        {!authorizedEmployee ? (
          <div className="rounded-3xl border border-slate-800 bg-slate-900/90 p-8 text-center shadow-2xl sm:p-12">
            <div className="mx-auto mb-6 flex h-28 w-28 items-center justify-center rounded-3xl border border-emerald-500/30 bg-emerald-500/10 text-emerald-400">
              <QrCode className="h-14 w-14" />
            </div>

            <h1 className="text-3xl font-bold tracking-tight text-white sm:text-5xl">
              ВІДСКАНУЙТЕ ВАШ БЕЙДЖ
            </h1>
            <p className="mt-3 text-base text-slate-400 sm:text-lg">
              Піднесіть персональну картку з QR-кодом до сканера
            </p>

            {statusNotice && (
              <div className="mx-auto mt-6 max-w-lg rounded-xl border border-amber-500/40 bg-amber-500/10 px-4 py-2.5 text-sm text-amber-200">
                {statusNotice}
              </div>
            )}

            <form onSubmit={handleFormSubmit} className="mx-auto mt-8 flex max-w-md flex-col gap-3">
              <input
                ref={scanInputRef}
                type="text"
                autoFocus
                autoComplete="off"
                value={scanInput}
                onChange={(event) => setScanInput(event.target.value)}
                placeholder="Очікування скану..."
                className="w-full rounded-2xl border border-emerald-500/40 bg-slate-950 px-5 py-4 text-center text-lg font-mono text-white placeholder-slate-500 focus:border-emerald-400 focus:outline-none focus:ring-2 focus:ring-emerald-500/20"
              />
              <button
                type="submit"
                disabled={isSubmitting}
                className="rounded-2xl bg-emerald-500 px-6 py-4 text-lg font-bold text-slate-950 transition hover:bg-emerald-400 disabled:opacity-50"
              >
                {isSubmitting ? "Перевірка..." : "Підтвердити"}
              </button>
            </form>
          </div>
        ) : (
          <div className="space-y-6">
            <div className="overflow-hidden rounded-3xl border border-emerald-500/30 bg-slate-900 shadow-xl">
              <div className="h-1.5 w-full bg-slate-800">
                <div
                  className="h-full bg-emerald-500 transition-all duration-500"
                  style={{ width: `${timeoutWidthPct}%` }}
                />
              </div>

              <div className="flex flex-wrap items-center justify-between gap-4 p-5 sm:p-6">
                <div>
                  <div className="text-xs font-medium uppercase tracking-wider text-emerald-400">
                    Привіт!
                  </div>
                  <div className="text-2xl font-bold text-white sm:text-3xl">
                    {authorizedEmployee.fullName}
                  </div>
                  <div className="mt-2 flex flex-wrap gap-3 text-sm">
                    <span className="rounded-lg bg-slate-950 px-3 py-1.5 text-slate-200">
                      Зроблено:{" "}
                      <strong className="tabular-nums text-emerald-400">
                        {(selectedSummary?.totalGoodQty ?? 0).toFixed(0)} шт
                      </strong>
                    </span>
                    <span className="rounded-lg bg-slate-950 px-3 py-1.5 text-slate-200">
                      Темп:{" "}
                      <strong className="tabular-nums text-sky-300">
                        {((selectedSummary?.shiftEfficiency ?? 0) * 100).toFixed(0)}%
                      </strong>
                    </span>
                    <span className="rounded-lg bg-slate-950 px-3 py-1.5 text-xs text-slate-400 tabular-nums">
                      Вихід через {secondsLeft} с
                    </span>
                  </div>
                </div>

                <button
                  type="button"
                  onClick={() => {
                    clearAuthorization();
                    focusScanInput();
                  }}
                  className="flex items-center gap-2 rounded-2xl border border-slate-700 bg-slate-950 px-5 py-3 text-sm font-semibold text-slate-200 transition hover:bg-slate-800"
                >
                  <LogOut className="h-4 w-4" />
                  Вийти
                </button>
              </div>

              {factoryProfile?.enablePersonalCheckIn && (
                <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-800 bg-slate-950/50 px-5 py-3">
                  <div className="flex flex-wrap items-center gap-2">
                    <button
                      type="button"
                      disabled={isSubmitting}
                      onClick={() => void handleCheckIn()}
                      className="flex items-center gap-1.5 rounded-xl border border-emerald-500/40 bg-emerald-500/15 px-4 py-2 text-xs font-semibold text-emerald-200 transition hover:bg-emerald-500/25 disabled:opacity-50"
                    >
                      <LogIn className="h-3.5 w-3.5" />
                      Check-in
                    </button>
                    <button
                      type="button"
                      disabled={isSubmitting}
                      onClick={() => void handleCheckOut()}
                      className="flex items-center gap-1.5 rounded-xl border border-amber-500/40 bg-amber-500/15 px-4 py-2 text-xs font-semibold text-amber-200 transition hover:bg-amber-500/25 disabled:opacity-50"
                    >
                      <LogOut className="h-3.5 w-3.5" />
                      Check-out
                    </button>
                  </div>
                  {attendanceFeedback && (
                    <span
                      className={`text-xs font-medium ${
                        attendanceFeedback.tone === "ok" ? "text-emerald-300" : "text-rose-300"
                      }`}
                    >
                      {attendanceFeedback.text}
                    </span>
                  )}
                </div>
              )}
            </div>

            {activeSession && (
              <div className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-sky-500/50 bg-sky-500/10 px-5 py-4">
                <div className="flex items-center gap-3">
                  <Clock className="h-6 w-6 animate-pulse text-sky-400" />
                  <div>
                    <div className="text-xs uppercase tracking-wider text-sky-300">
                      Активна інша робота
                    </div>
                    <div className="text-lg font-semibold text-white">{activeTaskName}</div>
                  </div>
                </div>
                <div className="flex items-center gap-3">
                  <span className="rounded-xl bg-slate-950 px-4 py-2 font-mono text-2xl font-bold tabular-nums text-sky-300">
                    {formatElapsed(activeSession.startedAt, nowMs)}
                  </span>
                  <button
                    type="button"
                    disabled={isSubmitting}
                    onClick={() => void handleStopTask()}
                    className="flex items-center gap-2 rounded-2xl bg-rose-500 px-6 py-3 text-base font-bold text-white hover:bg-rose-400 disabled:opacity-50"
                  >
                    <Square className="h-4 w-4 fill-current" />
                    Стоп
                  </button>
                </div>
              </div>
            )}

            <div className="rounded-3xl border-2 border-emerald-500/50 bg-emerald-500/5 p-8 text-center shadow-2xl sm:p-10">
              <h2 className="text-3xl font-bold tracking-tight text-white sm:text-5xl">
                ВІДСКАНУЙТЕ ПАЛЕТУ
              </h2>
              <p className="mt-2 text-base text-emerald-200/80">
                {defectQty > 0
                  ? `Буде записано брак: ${defectQty} шт`
                  : "Піднесіть етикетку палети або виробу до сканера"}
              </p>

              <form onSubmit={handleFormSubmit} className="mx-auto mt-6 flex max-w-lg flex-col gap-3">
                <input
                  ref={scanInputRef}
                  type="text"
                  autoFocus
                  autoComplete="off"
                  value={scanInput}
                  onChange={(event) => setScanInput(event.target.value)}
                  placeholder="Код палети..."
                  className="w-full rounded-2xl border border-emerald-500/60 bg-slate-950 px-5 py-4 text-center text-xl font-mono text-white placeholder-slate-500 focus:border-emerald-400 focus:outline-none focus:ring-2 focus:ring-emerald-500/20"
                />
                {factoryProfile?.allowPartialPalletScans && (
                  <input
                    type="number"
                    min="1"
                    step="1"
                    inputMode="numeric"
                    value={partialGoodQtyInput}
                    onChange={(event) => setPartialGoodQtyInput(event.target.value)}
                    placeholder="Кількість годних (частковий скан, необов'язково)"
                    className="w-full rounded-xl border border-slate-700 bg-slate-950 px-4 py-2.5 text-center text-sm tabular-nums text-white placeholder-slate-500 focus:border-emerald-400 focus:outline-none"
                  />
                )}
                <button
                  type="submit"
                  disabled={isSubmitting}
                  className="rounded-2xl bg-emerald-500 px-6 py-4 text-lg font-bold text-slate-950 transition hover:bg-emerald-400 disabled:opacity-50"
                >
                  {isSubmitting ? "Записуємо..." : "Зарахувати"}
                </button>
              </form>
            </div>

            <div className="grid gap-4 sm:grid-cols-2">
              <button
                type="button"
                onClick={() => {
                  bumpActivity();
                  setShowDefectModal(true);
                }}
                className={`flex items-center justify-center gap-3 rounded-2xl border px-6 py-5 text-lg font-bold transition ${
                  defectQty > 0
                    ? "border-rose-500 bg-rose-500/20 text-rose-100"
                    : "border-slate-700 bg-slate-900 text-white hover:border-rose-500/60 hover:bg-slate-800"
                }`}
              >
                <AlertTriangle className="h-6 w-6 text-rose-400" />
                <span>
                  {defectQty > 0
                    ? `Є брак: ${defectQty} шт${
                        factoryProfile?.requireDefectReason && defectReasonCode
                          ? ` (${DEFECT_REASON_OPTIONS.find((item) => item.code === defectReasonCode)?.label ?? defectReasonCode})`
                          : ""
                      }`
                    : "Є брак"}
                </span>
              </button>

              <button
                type="button"
                onClick={() => {
                  bumpActivity();
                  setShowAuxModal(true);
                }}
                className={`flex items-center justify-center gap-3 rounded-2xl border px-6 py-5 text-lg font-bold transition ${
                  activeSession
                    ? "border-sky-400 bg-sky-500/20 text-sky-100"
                    : "border-slate-700 bg-slate-900 text-white hover:border-sky-500/60 hover:bg-slate-800"
                }`}
              >
                <Wrench className="h-6 w-6 text-sky-400" />
                <span>Інша робота</span>
              </button>
            </div>
          </div>
        )}
      </main>

      {flash && (
        <div
          onClick={() => {
            if (flashTimerRef.current !== null) {
              window.clearTimeout(flashTimerRef.current);
              flashTimerRef.current = null;
            }
            setFlash(null);
            focusScanInput();
          }}
          className={`fixed inset-0 z-50 flex flex-col items-center justify-center p-6 text-center backdrop-blur-sm ${
            flash.tone === "success" ? "bg-emerald-950/92" : "bg-rose-950/94"
          }`}
        >
          {flash.tone === "success" ? (
            <CheckCircle2 className="mb-5 h-24 w-24 text-emerald-400" />
          ) : (
            <AlertTriangle className="mb-5 h-24 w-24 text-rose-400" />
          )}
          <div className="text-4xl font-extrabold tracking-tight text-white sm:text-6xl">
            {flash.title}
          </div>
          <div className="mt-4 max-w-2xl text-xl text-slate-100 sm:text-2xl">{flash.detail}</div>
          {flash.tone === "error" && (
            <button
              type="button"
              className="mt-8 rounded-2xl bg-white px-8 py-4 text-lg font-bold text-slate-950"
            >
              Зрозуміло
            </button>
          )}
        </div>
      )}

      {showDefectModal && (
        <div className="fixed inset-0 z-40 flex items-center justify-center bg-slate-950/85 p-4 backdrop-blur-sm">
          <div className="w-full max-w-md rounded-3xl border border-slate-700 bg-slate-900 p-6 shadow-2xl">
            <div className="mb-5 flex items-center justify-between">
              <h3 className="text-xl font-bold text-white">Скільки браку?</h3>
              <button
                type="button"
                onClick={() => {
                  setShowDefectModal(false);
                  focusScanInput();
                }}
                className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-800 hover:text-white"
              >
                <X className="h-5 w-5" />
              </button>
            </div>

            <div className="mb-5 flex items-center justify-center gap-4">
              <button
                type="button"
                onClick={() => {
                  setDefectQty((prev) => {
                    const next = Math.max(0, prev - 1);
                    if (next === 0) {
                      setDefectReasonCode("");
                      setDefectModalError(null);
                    }
                    return next;
                  });
                }}
                className="flex h-16 w-16 items-center justify-center rounded-2xl border border-slate-700 bg-slate-950 text-white hover:bg-slate-800"
              >
                <Minus className="h-7 w-7" />
              </button>
              <div className="min-w-24 text-center text-5xl font-extrabold tabular-nums text-rose-400">
                {defectQty}
              </div>
              <button
                type="button"
                onClick={() => setDefectQty((prev) => Math.min(999, prev + 1))}
                className="flex h-16 w-16 items-center justify-center rounded-2xl border border-slate-700 bg-slate-950 text-white hover:bg-slate-800"
              >
                <Plus className="h-7 w-7" />
              </button>
            </div>

            <div className="mb-6 grid grid-cols-4 gap-2">
              {[0, 1, 2, 5].map((preset) => (
                <button
                  key={preset}
                  type="button"
                  onClick={() => {
                    setDefectQty(preset);
                    if (preset === 0) {
                      setDefectReasonCode("");
                      setDefectModalError(null);
                    }
                  }}
                  className={`rounded-xl border py-3 text-base font-bold tabular-nums ${
                    defectQty === preset
                      ? "border-rose-500 bg-rose-500/20 text-rose-200"
                      : "border-slate-700 bg-slate-950 text-slate-200 hover:bg-slate-800"
                  }`}
                >
                  {preset}
                </button>
              ))}
            </div>

            {factoryProfile?.requireDefectReason && defectQty > 0 && (
              <div className="mb-6">
                <div className="mb-2 text-xs font-semibold uppercase tracking-wider text-rose-300">
                  Причина браку (обов'язково)
                </div>
                <div className="grid grid-cols-2 gap-2">
                  {DEFECT_REASON_OPTIONS.map((option) => (
                    <button
                      key={option.code}
                      type="button"
                      onClick={() => {
                        setDefectReasonCode(option.code);
                        setDefectModalError(null);
                      }}
                      className={`rounded-xl border px-3 py-3 text-sm font-bold transition ${
                        defectReasonCode === option.code
                          ? "border-rose-400 bg-rose-500/25 text-white"
                          : "border-slate-700 bg-slate-950 text-slate-300 hover:bg-slate-800"
                      }`}
                    >
                      {option.label}
                    </button>
                  ))}
                </div>
                {defectModalError && (
                  <div className="mt-2 rounded-lg border border-rose-500/40 bg-rose-500/10 px-3 py-1.5 text-xs text-rose-200">
                    {defectModalError}
                  </div>
                )}
              </div>
            )}

            <button
              type="button"
              onClick={() => {
                if (factoryProfile?.requireDefectReason && defectQty > 0 && !defectReasonCode) {
                  setDefectModalError("Оберіть причину браку.");
                  return;
                }
                setDefectModalError(null);
                setShowDefectModal(false);
                focusScanInput();
              }}
              className="w-full rounded-2xl bg-emerald-500 py-4 text-lg font-bold text-slate-950 hover:bg-emerald-400"
            >
              Готово
            </button>
          </div>
        </div>
      )}

      {showAuxModal && (
        <div className="fixed inset-0 z-40 flex items-center justify-center bg-slate-950/85 p-4 backdrop-blur-sm">
          <div className="w-full max-w-lg rounded-3xl border border-slate-700 bg-slate-900 p-6 shadow-2xl">
            <div className="mb-5 flex items-center justify-between">
              <h3 className="text-xl font-bold text-white">Інша робота</h3>
              <button
                type="button"
                onClick={() => {
                  setShowAuxModal(false);
                  focusScanInput();
                }}
                className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-800 hover:text-white"
              >
                <X className="h-5 w-5" />
              </button>
            </div>

            {activeSession ? (
              <div className="space-y-4 text-center">
                <div className="text-sm text-sky-300">Зараз виконується</div>
                <div className="text-2xl font-bold text-white">{activeTaskName}</div>
                <div className="font-mono text-4xl font-extrabold tabular-nums text-sky-300">
                  {formatElapsed(activeSession.startedAt, nowMs)}
                </div>
                <button
                  type="button"
                  disabled={isSubmitting}
                  onClick={() => void handleStopTask()}
                  className="flex w-full items-center justify-center gap-2 rounded-2xl bg-rose-500 py-4 text-lg font-bold text-white hover:bg-rose-400 disabled:opacity-50"
                >
                  <Square className="h-5 w-5 fill-current" />
                  Завершити
                </button>
              </div>
            ) : (
              <div className="space-y-5">
                {microTasks.length > 0 && (
                  <div>
                    <div className="mb-2 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wider text-amber-300">
                      <Zap className="h-3.5 w-3.5" />
                      Швидка відмітка (1 натиск)
                    </div>
                    <div className="grid gap-2.5 sm:grid-cols-2">
                      {microTasks.map((task) => (
                        <button
                          key={task.id}
                          type="button"
                          disabled={isSubmitting}
                          onClick={() => void handleMicroTask(task)}
                          className="flex items-center justify-between rounded-2xl border border-slate-700 bg-slate-950 px-4 py-4 text-left hover:border-amber-500/60 hover:bg-slate-800 disabled:opacity-50"
                        >
                          <span className="font-semibold text-white">{task.name}</span>
                          <span className="shrink-0 rounded-lg bg-amber-500/15 px-2 py-1 text-xs font-bold tabular-nums text-amber-300">
                            +{task.fixedMinutes} хв
                          </span>
                        </button>
                      ))}
                    </div>
                  </div>
                )}

                {timedTasks.length > 0 && (
                  <div>
                    <div className="mb-2 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wider text-sky-300">
                      <Clock className="h-3.5 w-3.5" />
                      Із таймером (Старт / Стоп)
                    </div>
                    <div className="grid gap-2.5 sm:grid-cols-2">
                      {timedTasks.map((task) => (
                        <button
                          key={task.id}
                          type="button"
                          disabled={isSubmitting}
                          onClick={() => void handleStartTask(task)}
                          className="flex items-center justify-between rounded-2xl border border-slate-700 bg-slate-950 px-4 py-4 text-left hover:border-sky-500/60 hover:bg-slate-800 disabled:opacity-50"
                        >
                          <span className="font-semibold text-white">{task.name}</span>
                          <Play className="h-5 w-5 shrink-0 fill-sky-400 text-sky-400" />
                        </button>
                      ))}
                    </div>
                  </div>
                )}
              </div>
            )}
          </div>
        </div>
      )}

      {showSettingsModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/85 p-4 backdrop-blur-sm">
          <div className="w-full max-w-md rounded-2xl border border-slate-700 bg-slate-900 p-6 shadow-2xl">
            <div className="mb-4 flex items-center justify-between">
              <h3 className="text-lg font-semibold text-white">Налаштування станції</h3>
              <button
                type="button"
                onClick={() => {
                  setShowSettingsModal(false);
                  focusScanInput();
                }}
                className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-800 hover:text-white"
              >
                <X className="h-5 w-5" />
              </button>
            </div>

            {!settingsUnlocked ? (
              <form onSubmit={(event) => void handleVerifySettingsPin(event)} className="space-y-4">
                <p className="text-sm text-slate-400">
                  Введіть PIN майстра або адміністратора, щоб змінити дільницю або перейти в інший кабінет.
                </p>
                {settingsError && (
                  <div className="rounded-xl border border-rose-500/40 bg-rose-500/10 px-3 py-2 text-sm text-rose-200">
                    {settingsError}
                  </div>
                )}
                <input
                  type="password"
                  inputMode="numeric"
                  autoFocus
                  value={settingsPin}
                  onChange={(event) => setSettingsPin(event.target.value)}
                  placeholder="PIN"
                  className="w-full rounded-xl border border-slate-700 bg-slate-950 px-4 py-3 text-center font-mono text-xl tracking-[0.35em] text-white"
                />
                <button
                  type="submit"
                  disabled={isCheckingPin}
                  className="w-full rounded-xl bg-sky-500 py-3 text-sm font-semibold text-slate-950 hover:bg-sky-400 disabled:opacity-50"
                >
                  {isCheckingPin ? "Перевірка..." : "Відкрити"}
                </button>
              </form>
            ) : (
              <div className="space-y-4">
                <div>
                  <label className="mb-1.5 block text-xs text-slate-400">Тип робочого місця</label>
                  <select
                    value={workstationTypeId}
                    onChange={(event) => handleChangeWorkstation(event.target.value)}
                    className="w-full rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm text-white"
                  >
                    <option value="">Усі типи робочих місць</option>
                    {workstationTypes
                      .filter((item) => item.isActive)
                      .map((item) => (
                        <option key={item.id} value={String(item.id)}>
                          {item.code} — {item.name}
                        </option>
                      ))}
                  </select>
                </div>

                <div>
                  <label className="mb-1.5 block text-xs text-slate-400">Закріплена операція</label>
                  <select
                    value={selectedOperationCode}
                    onChange={(event) => handleChangeOperation(event.target.value)}
                    className="w-full rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm text-white"
                  >
                    {visibleOperations.map((operation) => (
                      <option key={operation.id} value={operation.code}>
                        {operation.code} — {operation.name}
                      </option>
                    ))}
                  </select>
                </div>

                <label className="flex items-center gap-2 text-sm text-slate-200">
                  <input
                    type="checkbox"
                    checked={resetAfterScan}
                    onChange={(event) => handleToggleReset(event.target.checked)}
                    className="rounded border-slate-600 bg-slate-950 text-emerald-500"
                  />
                  Скидати бейдж після кожного скану палети
                </label>

                <div className="border-t border-slate-800 pt-4">
                  <div className="mb-2 text-xs text-slate-400">Перейти до розділу</div>
                  <div className="grid grid-cols-3 gap-2">
                    <button
                      type="button"
                      onClick={() => onNavigate("supervisor")}
                      className="rounded-xl border border-sky-500/40 bg-sky-500/10 py-2 text-xs font-semibold text-sky-200 hover:bg-sky-500/20"
                    >
                      Майстер
                    </button>
                    <button
                      type="button"
                      onClick={() => onNavigate("admin")}
                      className="rounded-xl border border-violet-500/40 bg-violet-500/10 py-2 text-xs font-semibold text-violet-200 hover:bg-violet-500/20"
                    >
                      Адмін
                    </button>
                    <button
                      type="button"
                      onClick={() => onNavigate("tv")}
                      className="rounded-xl border border-emerald-500/40 bg-emerald-500/10 py-2 text-xs font-semibold text-emerald-200 hover:bg-emerald-500/20"
                    >
                      TV-табло
                    </button>
                  </div>
                </div>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
