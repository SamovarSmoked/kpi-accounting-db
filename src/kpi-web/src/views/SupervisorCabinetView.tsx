import { type FormEvent, useCallback, useEffect, useMemo, useState } from "react";
import {
  Bluetooth,
  Check,
  Coins,
  Lock,
  Plus,
  Printer,
  QrCode,
  RefreshCw,
  ShieldAlert,
  Usb,
  UserPlus,
  X
} from "lucide-react";
import { QRCodeSVG } from "qrcode.react";
import {
  ApiRequestError,
  getSupervisorPin,
  kpiApi,
  setSupervisorPin
} from "../api/kpiApi";
import { QrLabelModal, type QrLabelTarget } from "../components/QrLabelModal";
import type {
  AuxiliaryTask,
  AuxiliaryWorkLog,
  Employee,
  Pallet,
  Product,
  ShiftPayrollResponse
} from "../types/kpi";
import {
  buildTsplLabel,
  downloadTsplFile,
  LABEL_SIZE_PRESETS,
  type LabelSizePreset,
  type PrinterTransport,
  tsplPrinterClient
} from "../utils/tsplPrinter";

interface SupervisorCabinetViewProps {
  pallets: Pallet[];
  products: Product[];
  auxiliaryTasks: AuxiliaryTask[];
  auxiliaryLogs: AuxiliaryWorkLog[];
  refreshKey: number;
  onRefresh: () => Promise<void>;
}

type ManagementTab = "employee" | "operation" | "pallet";
type QrCatalogTab = "employees" | "pallets";

function buildEmployeeQrTarget(employee: Employee): QrLabelTarget {
  const payload = employee.qrToken || employee.badgeCode;
  return {
    kind: "employee",
    id: employee.id,
    title: employee.fullName,
    subtitle: `${employee.badgeCode} · ${employee.roleTitle}`,
    qrPayload: payload,
    filename: `badge-${employee.badgeCode.toLowerCase()}.tspl`
  };
}

function buildPalletQrTarget(pallet: Pallet, products: Product[]): QrLabelTarget {
  const product = products.find((item) => item.id === pallet.productId);
  return {
    kind: "pallet",
    id: pallet.id,
    title: pallet.qrCode,
    subtitle: product
      ? `${product.sku} · ${pallet.plannedQty} шт.`
      : `${pallet.plannedQty} шт.`,
    qrPayload: pallet.qrCode,
    filename: `pallet-${pallet.qrCode.toLowerCase()}.tspl`
  };
}

export function SupervisorCabinetView({
  pallets,
  products,
  auxiliaryTasks,
  auxiliaryLogs,
  refreshKey,
  onRefresh
}: SupervisorCabinetViewProps) {
  const [isUnlocked, setIsUnlocked] = useState(false);
  const [isCheckingPin, setIsCheckingPin] = useState(() => getSupervisorPin().length > 0);
  const [pinInput, setPinInput] = useState("");
  const [pinError, setPinError] = useState<string | null>(null);
  const [employees, setEmployees] = useState<Employee[]>([]);

  const [approverName, setApproverName] = useState("Майстер зміни");
  const [hourlyRate, setHourlyRate] = useState("150");
  const [payroll, setPayroll] = useState<ShiftPayrollResponse | null>(null);
  const [payrollError, setPayrollError] = useState<string | null>(null);
  const [actionMessage, setActionMessage] = useState<{ tone: "ok" | "err"; text: string } | null>(null);
  const [isBusy, setIsBusy] = useState(false);

  const [managementTab, setManagementTab] = useState<ManagementTab>("employee");
  const [qrTab, setQrTab] = useState<QrCatalogTab>("employees");
  const [qrSearch, setQrSearch] = useState("");
  const [qrTarget, setQrTarget] = useState<QrLabelTarget | null>(null);

  const [labelSize, setLabelSize] = useState<LabelSizePreset>("58x40");
  const [autoPrintOnCreate, setAutoPrintOnCreate] = useState(true);
  const [serverRfcommSupported, setServerRfcommSupported] = useState(false);
  const [serverBtEnabled, setServerBtEnabled] = useState<boolean>(() => {
    try {
      return window.localStorage.getItem("kpi.serverBtEnabled") === "true";
    } catch {
      return false;
    }
  });
  const [serverBtMac, setServerBtMac] = useState<string>(() => {
    try {
      return window.localStorage.getItem("kpi.serverBtMac") ?? "";
    } catch {
      return "";
    }
  });
  const [printerState, setPrinterState] = useState<{
    transport: PrinterTransport;
    deviceName: string | null;
    connected: boolean;
  }>(() => tsplPrinterClient.getStatus());

  const [empBadge, setEmpBadge] = useState("");
  const [empName, setEmpName] = useState("");
  const [empRole, setEmpRole] = useState("Оператор");

  const [opCode, setOpCode] = useState("");
  const [opName, setOpName] = useState("");
  const [opNorm, setOpNorm] = useState("20");
  const [opWeight, setOpWeight] = useState("1.0");
  const [opIsPacking, setOpIsPacking] = useState(false);
  const [opIsFinalSale, setOpIsFinalSale] = useState(false);

  const [palletQr, setPalletQr] = useState("");
  const [palletProductId, setPalletProductId] = useState("");
  const [palletQty, setPalletQty] = useState("50");

  useEffect(() => {
    if (!palletProductId && products.length > 0) {
      setPalletProductId(String(products[0].id));
    }
  }, [products, palletProductId]);

  const lockCabinet = useCallback((message?: string) => {
    setSupervisorPin(null);
    setIsUnlocked(false);
    setEmployees([]);
    setPayroll(null);
    setPinInput("");
    setPinError(message ?? null);
  }, []);

  const handleUnauthorizedError = useCallback(
    (error: unknown) => {
      if (error instanceof ApiRequestError && error.statusCode === 401) {
        lockCabinet("Сесію майстра скинуто. Введіть PIN знову.");
        return true;
      }
      return false;
    },
    [lockCabinet]
  );

  const loadSupervisorEmployees = useCallback(async () => {
    try {
      const list = await kpiApi.getSupervisorEmployees();
      setEmployees(list);
    } catch (error) {
      if (!handleUnauthorizedError(error)) {
        setActionMessage({
          tone: "err",
          text: error instanceof ApiRequestError
            ? error.message
            : "Не вдалося завантажити список бейджів."
        });
      }
    }
  }, [handleUnauthorizedError]);

  const loadPayroll = useCallback(async () => {
    const parsedRate = Number(hourlyRate);
    try {
      const response = await kpiApi.getShiftPayroll(
        Number.isFinite(parsedRate) && parsedRate >= 0 ? parsedRate : undefined
      );
      setPayroll(response);
      setPayrollError(null);
    } catch (error) {
      if (!handleUnauthorizedError(error)) {
        setPayrollError(
          error instanceof ApiRequestError ? error.message : "Не вдалося завантажити розрахунок."
        );
      }
    }
  }, [hourlyRate, handleUnauthorizedError]);

  useEffect(() => {
    const storedPin = getSupervisorPin();
    if (!storedPin) {
      setIsCheckingPin(false);
      return;
    }

    let cancelled = false;
    const verifyStored = async () => {
      try {
        await kpiApi.verifySupervisorPin(storedPin);
        if (!cancelled) {
          setIsUnlocked(true);
          setPinError(null);
        }
      } catch {
        if (!cancelled) {
          setSupervisorPin(null);
          setIsUnlocked(false);
        }
      } finally {
        if (!cancelled) {
          setIsCheckingPin(false);
        }
      }
    };

    void verifyStored();
    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    if (!isUnlocked) {
      return;
    }
    void loadPayroll();
    void loadSupervisorEmployees();
  }, [isUnlocked, loadPayroll, loadSupervisorEmployees, refreshKey]);

  const handleUnlockSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const candidate = pinInput.trim();
    if (!candidate) {
      setPinError("Введіть PIN майстра.");
      return;
    }

    setIsBusy(true);
    try {
      await kpiApi.verifySupervisorPin(candidate);
      setSupervisorPin(candidate);
      setIsUnlocked(true);
      setPinInput("");
      setPinError(null);
    } catch (error) {
      setPinError(
        error instanceof ApiRequestError ? error.message : "Не вдалося перевірити PIN."
      );
    } finally {
      setIsBusy(false);
    }
  };

  useEffect(() => {
    let cancelled = false;
    const loadPrinterStatus = async () => {
      try {
        const status = await kpiApi.getTsplPrinterStatus();
        if (cancelled) {
          return;
        }
        setServerRfcommSupported(status.serverRfcommSupported);
        if (status.defaultBluetoothMac) {
          setServerBtMac((current) => current || status.defaultBluetoothMac);
        }
      } catch {
        if (!cancelled) {
          setServerRfcommSupported(false);
        }
      }
    };
    void loadPrinterStatus();
    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    try {
      window.localStorage.setItem("kpi.serverBtEnabled", String(serverBtEnabled));
    } catch {
      return;
    }
  }, [serverBtEnabled]);

  useEffect(() => {
    try {
      window.localStorage.setItem("kpi.serverBtMac", serverBtMac);
    } catch {
      return;
    }
  }, [serverBtMac]);

  const pendingLogs = useMemo(
    () => auxiliaryLogs.filter((log) => log.status === "pending_approval"),
    [auxiliaryLogs]
  );

  const filteredEmployees = useMemo(() => {
    const query = qrSearch.trim().toLowerCase();
    if (!query) {
      return employees;
    }
    return employees.filter(
      (employee) =>
        employee.fullName.toLowerCase().includes(query) ||
        employee.badgeCode.toLowerCase().includes(query) ||
        (employee.qrToken ?? "").toLowerCase().includes(query)
    );
  }, [employees, qrSearch]);

  const filteredPallets = useMemo(() => {
    const query = qrSearch.trim().toLowerCase();
    if (!query) {
      return pallets;
    }
    return pallets.filter((pallet) => pallet.qrCode.toLowerCase().includes(query));
  }, [pallets, qrSearch]);

  const syncPrinterStatus = () => {
    setPrinterState(tsplPrinterClient.getStatus());
  };

  const handleConnectBle = async () => {
    setIsBusy(true);
    try {
      const name = await tsplPrinterClient.connectBluetooth();
      syncPrinterStatus();
      setActionMessage({ tone: "ok", text: `Підключено BLE TSPL-принтер: ${name}.` });
    } catch (error) {
      syncPrinterStatus();
      setActionMessage({
        tone: "err",
        text: error instanceof Error ? error.message : "Не вдалося підключитися через Web Bluetooth."
      });
    } finally {
      setIsBusy(false);
    }
  };

  const handleConnectSerial = async () => {
    setIsBusy(true);
    try {
      const name = await tsplPrinterClient.connectSerial();
      syncPrinterStatus();
      setActionMessage({ tone: "ok", text: `Підключено ${name}.` });
    } catch (error) {
      syncPrinterStatus();
      setActionMessage({
        tone: "err",
        text: error instanceof Error ? error.message : "Не вдалося підключити COM / Serial порт."
      });
    } finally {
      setIsBusy(false);
    }
  };

  const handleDisconnectPrinter = async () => {
    await tsplPrinterClient.disconnect();
    syncPrinterStatus();
    setActionMessage({ tone: "ok", text: "TSPL-принтер відключено." });
  };

  const sendOrDownloadTspl = async (tsplContent: string, filename: string) => {
    const status = tsplPrinterClient.getStatus();
    if (!status.connected) {
      downloadTsplFile(filename, tsplContent);
      setActionMessage({
        tone: "ok",
        text: `Принтер не підключено — збережено файл ${filename} для прямого друку TSPL.`
      });
      return;
    }

    setIsBusy(true);
    try {
      await tsplPrinterClient.printRawTspl(tsplContent);
      setActionMessage({
        tone: "ok",
        text: `Етикетку відправлено на ${status.deviceName ?? "TSPL-принтер"}.`
      });
    } catch (error) {
      syncPrinterStatus();
      setActionMessage({
        tone: "err",
        text: error instanceof Error ? error.message : "Помилка відправки TSPL-команд."
      });
    } finally {
      setIsBusy(false);
    }
  };

  const sendViaServerBluetooth = async (tsplContent: string) => {
    const mac = serverBtMac.trim();
    if (!serverBtEnabled) {
      setActionMessage({
        tone: "err",
        text: "Увімкніть перемикач «Серверний BT (RFCOMM)»."
      });
      return;
    }
    if (!mac) {
      setActionMessage({
        tone: "err",
        text: "Вкажіть MAC-адресу Bluetooth-принтера."
      });
      return;
    }

    setIsBusy(true);
    try {
      const result = await kpiApi.printTsplViaServer(mac, tsplContent);
      setActionMessage({
        tone: "ok",
        text: `Надруковано через серверний BT (${result.bluetoothMac}): ${result.bytesSent} байт.`
      });
    } catch (error) {
      if (!handleUnauthorizedError(error)) {
        setActionMessage({
          tone: "err",
          text: error instanceof ApiRequestError
            ? error.message
            : "Не вдалося виконати друк через серверний BT."
        });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handlePrintTargetServerBt = async (target: QrLabelTarget) => {
    const tspl = buildTsplLabel({
      title: target.title,
      subtitle: target.subtitle,
      qrPayload: target.qrPayload,
      size: labelSize
    });
    await sendViaServerBluetooth(tspl);
  };

  const handleTestServerBt = async () => {
    const testTspl = buildTsplLabel({
      title: "KPI SYSTEM",
      subtitle: "BT RFCOMM TEST",
      qrPayload: "KPIW:TEST:000000000001",
      size: labelSize
    });
    await sendViaServerBluetooth(testTspl);
  };

  const handlePrintTarget = async (target: QrLabelTarget) => {
    const tspl = buildTsplLabel({
      title: target.title,
      subtitle: target.subtitle,
      qrPayload: target.qrPayload,
      size: labelSize
    });
    await sendOrDownloadTspl(tspl, target.filename);
  };

  const handleRegenerateQr = async (employeeId: number) => {
    setIsBusy(true);
    try {
      const updated = await kpiApi.regenerateEmployeeQr(employeeId);
      const nextTarget = buildEmployeeQrTarget(updated);
      setQrTarget(nextTarget);
      setActionMessage({
        tone: "ok",
        text: `Оновлено QR-токен для ${updated.fullName} (${updated.badgeCode}). Старий бейдж недійсний.`
      });
      await onRefresh();
    } catch (error) {
      if (!handleUnauthorizedError(error)) {
        setActionMessage({
          tone: "err",
          text: error instanceof ApiRequestError ? error.message : "Не вдалося перевипустити QR."
        });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleDecision = async (logId: number, approve: boolean) => {
    if (!approverName.trim()) {
      setActionMessage({ tone: "err", text: "Вкажіть ім'я майстра перед підтвердженням." });
      return;
    }
    setIsBusy(true);
    try {
      await kpiApi.approveAuxiliary(logId, approverName.trim(), approve);
      setActionMessage({
        tone: "ok",
        text: approve ? `Запис #${logId} підтверджено.` : `Запис #${logId} відхилено.`
      });
      await onRefresh();
    } catch (error) {
      if (!handleUnauthorizedError(error)) {
        setActionMessage({
          tone: "err",
          text: error instanceof ApiRequestError ? error.message : "Помилка оновлення статусу."
        });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleCreateEmployee = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setIsBusy(true);
    try {
      const created = await kpiApi.createEmployee({
        badgeCode: empBadge.trim(),
        fullName: empName.trim(),
        defaultShiftId: payroll?.activeShift.id ?? null,
        roleTitle: empRole.trim() || "Оператор"
      });
      setEmpBadge("");
      setEmpName("");
      const target = buildEmployeeQrTarget(created);
      setQrTarget(target);
      setActionMessage({
        tone: "ok",
        text: `Додано працівника ${created.badgeCode} — ${created.fullName}. QR-токен згенеровано.`
      });
      if (autoPrintOnCreate) {
        if (serverBtEnabled && serverBtMac.trim().length >= 12) {
          await handlePrintTargetServerBt(target);
        } else if (tsplPrinterClient.getStatus().connected) {
          await handlePrintTarget(target);
        }
      }
      await onRefresh();
    } catch (error) {
      if (!handleUnauthorizedError(error)) {
        setActionMessage({
          tone: "err",
          text: error instanceof ApiRequestError ? error.message : "Не вдалося додати працівника."
        });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleCreateOperation = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setIsBusy(true);
    try {
      const created = await kpiApi.createOperation({
        code: opCode.trim(),
        name: opName.trim(),
        normPerHour: Number(opNorm),
        kpiWeight: Number(opWeight),
        isPacking: opIsPacking,
        isFinalSale: opIsFinalSale
      });
      setOpCode("");
      setOpName("");
      setActionMessage({ tone: "ok", text: `Додано операцію ${created.code} — ${created.name}.` });
      await onRefresh();
    } catch (error) {
      if (!handleUnauthorizedError(error)) {
        setActionMessage({
          tone: "err",
          text: error instanceof ApiRequestError ? error.message : "Не вдалося додати операцію."
        });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleCreatePallet = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setIsBusy(true);
    try {
      const created = await kpiApi.createPallet({
        qrCode: palletQr.trim(),
        productId: Number(palletProductId),
        plannedQty: Number(palletQty)
      });
      setPalletQr("");
      const target = buildPalletQrTarget(created, products);
      setQrTarget(target);
      setActionMessage({ tone: "ok", text: `Додано палету ${created.qrCode}.` });
      if (autoPrintOnCreate) {
        if (serverBtEnabled && serverBtMac.trim().length >= 12) {
          await handlePrintTargetServerBt(target);
        } else if (tsplPrinterClient.getStatus().connected) {
          await handlePrintTarget(target);
        }
      }
      await onRefresh();
    } catch (error) {
      if (!handleUnauthorizedError(error)) {
        setActionMessage({
          tone: "err",
          text: error instanceof ApiRequestError ? error.message : "Не вдалося додати палету."
        });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleNextShift = async () => {
    setIsBusy(true);
    try {
      const nextShift = await kpiApi.switchToNextShift();
      setActionMessage({ tone: "ok", text: `Активовано нову зміну: ${nextShift.name}.` });
      await onRefresh();
    } catch (error) {
      if (!handleUnauthorizedError(error)) {
        setActionMessage({
          tone: "err",
          text: error instanceof ApiRequestError ? error.message : "Не вдалося перемкнути зміну."
        });
      }
    } finally {
      setIsBusy(false);
    }
  };

  if (isCheckingPin) {
    return (
      <div className="flex items-center justify-center rounded-2xl border border-slate-800 bg-slate-900 py-16 text-sm text-slate-400">
        Перевірка доступу майстра...
      </div>
    );
  }

  if (!isUnlocked) {
    return (
      <div className="mx-auto max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 shadow-xl">
        <div className="mb-4 flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-amber-500/15 text-amber-400 ring-1 ring-amber-500/30">
            <Lock className="h-5 w-5" />
          </div>
          <div>
            <h2 className="text-lg font-semibold text-white">Кабінет майстра</h2>
            <div className="text-xs text-slate-400">Для доступу введіть PIN-код зміни</div>
          </div>
        </div>

        {pinError && (
          <div className="mb-4 rounded-xl border border-rose-500/40 bg-rose-500/10 px-4 py-2.5 text-sm text-rose-200">
            {pinError}
          </div>
        )}

        <form onSubmit={(event) => void handleUnlockSubmit(event)} className="space-y-4">
          <input
            type="password"
            autoFocus
            inputMode="numeric"
            value={pinInput}
            onChange={(event) => setPinInput(event.target.value)}
            placeholder="PIN-код майстра"
            className="w-full rounded-xl border border-slate-700 bg-slate-950 px-4 py-3 text-base tracking-widest text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
          />
          <button
            type="submit"
            disabled={isBusy}
            className="flex w-full items-center justify-center gap-2 rounded-xl bg-emerald-500 px-4 py-3 text-sm font-semibold text-slate-950 transition hover:bg-emerald-400 disabled:opacity-50"
          >
            <Lock className="h-4 w-4" />
            {isBusy ? "Перевірка..." : "Розблокувати кабінет"}
          </button>
        </form>
      </div>
    );
  }

  return (
    <>
      <div className={qrTarget ? "no-print space-y-6" : "space-y-6"}>
        <div className="flex items-center justify-end">
          <button
            type="button"
            onClick={() => lockCabinet()}
            className="flex items-center gap-1.5 rounded-xl border border-slate-700 bg-slate-900 px-3.5 py-2 text-xs font-semibold text-slate-200 hover:bg-slate-800"
          >
            <Lock className="h-3.5 w-3.5 text-amber-400" />
            Заблокувати кабінет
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

        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5 shadow-lg">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2.5">
              <QrCode className="h-5 w-5 text-emerald-400" />
              <div>
                <h2 className="text-lg font-semibold text-white">
                  Генератор QR-кодів та синхронізація TSPL
                </h2>
                <div className="text-xs text-slate-400">
                  {printerState.connected
                    ? `Підключено (${printerState.transport.toUpperCase()}): ${printerState.deviceName}`
                    : "Принтер не підключено — доступний браузерний друк та завантаження .tspl"}
                </div>
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              <select
                value={labelSize}
                onChange={(event) => setLabelSize(event.target.value as LabelSizePreset)}
                className="rounded-lg border border-slate-700 bg-slate-950 px-2.5 py-1.5 text-xs text-white focus:border-emerald-500 focus:outline-none"
              >
                {(Object.keys(LABEL_SIZE_PRESETS) as LabelSizePreset[]).map((presetKey) => (
                  <option key={presetKey} value={presetKey}>
                    {LABEL_SIZE_PRESETS[presetKey].label}
                  </option>
                ))}
              </select>

              {!printerState.connected ? (
                <>
                  <button
                    type="button"
                    disabled={isBusy}
                    onClick={() => void handleConnectBle()}
                    className="flex items-center gap-1.5 rounded-lg border border-sky-500/40 bg-sky-500/15 px-3 py-1.5 text-xs font-semibold text-sky-300 hover:bg-sky-500/25 disabled:opacity-50"
                  >
                    <Bluetooth className="h-3.5 w-3.5" />
                    BLE принтер
                  </button>
                  <button
                    type="button"
                    disabled={isBusy}
                    onClick={() => void handleConnectSerial()}
                    className="flex items-center gap-1.5 rounded-lg border border-indigo-500/40 bg-indigo-500/15 px-3 py-1.5 text-xs font-semibold text-indigo-300 hover:bg-indigo-500/25 disabled:opacity-50"
                  >
                    <Usb className="h-3.5 w-3.5" />
                    COM / Serial
                  </button>
                </>
              ) : (
                <button
                  type="button"
                  disabled={isBusy}
                  onClick={() => void handleDisconnectPrinter()}
                  className="flex items-center gap-1.5 rounded-lg border border-rose-500/40 bg-rose-500/15 px-3 py-1.5 text-xs font-semibold text-rose-300 hover:bg-rose-500/25 disabled:opacity-50"
                >
                  <X className="h-3.5 w-3.5" />
                  Відключити
                </button>
              )}
            </div>
          </div>

          <div className="mb-4 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-slate-800 bg-slate-950/80 px-4 py-3">
            <div className="flex flex-wrap items-center gap-3">
              <button
                type="button"
                role="switch"
                aria-checked={serverBtEnabled}
                onClick={() => setServerBtEnabled((previous) => !previous)}
                className={`relative inline-flex h-6 w-11 shrink-0 items-center rounded-full transition ${
                  serverBtEnabled ? "bg-emerald-500" : "bg-slate-700"
                }`}
              >
                <span
                  className={`inline-block h-4 w-4 transform rounded-full bg-white transition ${
                    serverBtEnabled ? "translate-x-6" : "translate-x-1"
                  }`}
                />
              </button>
              <div>
                <div className="text-xs font-semibold text-white">
                  Серверний BT (RFCOMM)
                </div>
                <div className="text-[11px] text-slate-400">
                  {serverRfcommSupported
                    ? "Хост Windows підтримує прямий друк TSPL"
                    : "Увімкніть на Windows-сервері або перевірте статус API"}
                </div>
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              <input
                type="text"
                value={serverBtMac}
                onChange={(event) => setServerBtMac(event.target.value)}
                placeholder="AA:BB:CC:DD:EE:FF"
                className="w-44 rounded-lg border border-slate-700 bg-slate-900 px-3 py-1.5 font-mono text-xs text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
              />
              <button
                type="button"
                disabled={isBusy || !serverBtEnabled || serverBtMac.trim().length < 12}
                onClick={() => void handleTestServerBt()}
                className="flex items-center gap-1.5 rounded-lg bg-emerald-500 px-3 py-1.5 text-xs font-semibold text-slate-950 hover:bg-emerald-400 disabled:cursor-not-allowed disabled:opacity-45"
              >
                <Bluetooth className="h-3.5 w-3.5" />
                Тест BT (Сервер)
              </button>
            </div>
          </div>

          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2">
              <button
                type="button"
                onClick={() => setQrTab("employees")}
                className={`rounded-lg px-3 py-1.5 text-xs font-semibold ${
                  qrTab === "employees"
                    ? "bg-emerald-500 text-slate-950"
                    : "bg-slate-800 text-slate-300 hover:text-white"
                }`}
              >
                Бейджі працівників ({employees.length})
              </button>
              <button
                type="button"
                onClick={() => setQrTab("pallets")}
                className={`rounded-lg px-3 py-1.5 text-xs font-semibold ${
                  qrTab === "pallets"
                    ? "bg-emerald-500 text-slate-950"
                    : "bg-slate-800 text-slate-300 hover:text-white"
                }`}
              >
                Етикетки палет ({pallets.length})
              </button>
            </div>

            <div className="flex flex-wrap items-center gap-3">
              <label className="flex items-center gap-1.5 text-xs text-slate-300">
                <input
                  type="checkbox"
                  checked={autoPrintOnCreate}
                  onChange={(event) => setAutoPrintOnCreate(event.target.checked)}
                  className="rounded border-slate-600 bg-slate-950 text-emerald-500"
                />
                Автодрук TSPL при створенні
              </label>
              <input
                type="text"
                value={qrSearch}
                onChange={(event) => setQrSearch(event.target.value)}
                placeholder="Пошук за кодом або ПІБ..."
                className="rounded-lg border border-slate-700 bg-slate-950 px-3 py-1.5 text-xs text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
              />
            </div>
          </div>

          {qrTab === "employees" ? (
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              {filteredEmployees.slice(0, 18).map((employee) => {
                const target = buildEmployeeQrTarget(employee);
                return (
                  <div
                    key={employee.id}
                    className="flex items-center justify-between gap-3 rounded-xl border border-slate-800 bg-slate-950 p-3"
                  >
                    <button
                      type="button"
                      onClick={() => setQrTarget(target)}
                      className="shrink-0 rounded-lg bg-white p-1.5 transition hover:scale-105"
                    >
                      <QRCodeSVG value={target.qrPayload} size={52} level="L" />
                    </button>
                    <div className="min-w-0 flex-1">
                      <div className="truncate text-sm font-semibold text-white">
                        {employee.fullName}
                      </div>
                      <div className="text-xs font-mono text-emerald-400">{employee.badgeCode}</div>
                      <div className="truncate font-mono text-[10px] text-slate-500">
                        {target.qrPayload}
                      </div>
                      <div className="mt-2 flex flex-wrap items-center gap-1.5">
                        {serverBtEnabled && (
                          <button
                            type="button"
                            disabled={isBusy || serverBtMac.trim().length < 12}
                            onClick={() => void handlePrintTargetServerBt(target)}
                            className="flex items-center gap-1 rounded-md bg-emerald-500/20 px-2 py-1 text-[11px] font-semibold text-emerald-300 hover:bg-emerald-500/30 disabled:opacity-45"
                          >
                            <Bluetooth className="h-3 w-3" />
                            BT
                          </button>
                        )}
                        <button
                          type="button"
                          onClick={() => void handlePrintTarget(target)}
                          className="flex items-center gap-1 rounded-md bg-slate-800 px-2 py-1 text-[11px] font-medium text-slate-200 hover:bg-slate-700"
                        >
                          <Printer className="h-3 w-3" />
                          TSPL
                        </button>
                        <button
                          type="button"
                          onClick={() => setQrTarget(target)}
                          className="rounded-md bg-slate-800 px-2 py-1 text-[11px] font-medium text-sky-300 hover:bg-slate-700"
                        >
                          Відкрити
                        </button>
                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() => void handleRegenerateQr(employee.id)}
                          className="rounded-md bg-amber-500/15 px-2 py-1 text-[11px] font-medium text-amber-300 hover:bg-amber-500/25 disabled:opacity-50"
                          title="Перевипустити QR-токен"
                        >
                          <RefreshCw className="h-3 w-3" />
                        </button>
                      </div>
                    </div>
                  </div>
                );
              })}
            </div>
          ) : (
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              {filteredPallets.slice(0, 18).map((pallet) => {
                const target = buildPalletQrTarget(pallet, products);
                return (
                  <div
                    key={pallet.id}
                    className="flex items-center justify-between gap-3 rounded-xl border border-slate-800 bg-slate-950 p-3"
                  >
                    <button
                      type="button"
                      onClick={() => setQrTarget(target)}
                      className="shrink-0 rounded-lg bg-white p-1.5 transition hover:scale-105"
                    >
                      <QRCodeSVG value={target.qrPayload} size={52} level="L" />
                    </button>
                    <div className="min-w-0 flex-1">
                      <div className="truncate font-mono text-sm font-semibold text-white">
                        {pallet.qrCode}
                      </div>
                      <div className="text-xs text-slate-400">
                        {pallet.plannedQty} шт. · {pallet.status}
                      </div>
                      <div className="mt-2 flex flex-wrap items-center gap-1.5">
                        {serverBtEnabled && (
                          <button
                            type="button"
                            disabled={isBusy || serverBtMac.trim().length < 12}
                            onClick={() => void handlePrintTargetServerBt(target)}
                            className="flex items-center gap-1 rounded-md bg-emerald-500/20 px-2 py-1 text-[11px] font-semibold text-emerald-300 hover:bg-emerald-500/30 disabled:opacity-45"
                          >
                            <Bluetooth className="h-3 w-3" />
                            BT
                          </button>
                        )}
                        <button
                          type="button"
                          onClick={() => void handlePrintTarget(target)}
                          className="flex items-center gap-1 rounded-md bg-slate-800 px-2 py-1 text-[11px] font-medium text-slate-200 hover:bg-slate-700"
                        >
                          <Printer className="h-3 w-3" />
                          TSPL
                        </button>
                        <button
                          type="button"
                          onClick={() => setQrTarget(target)}
                          className="rounded-md bg-slate-800 px-2 py-1 text-[11px] font-medium text-sky-300 hover:bg-slate-700"
                        >
                          Відкрити
                        </button>
                      </div>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </section>

        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5 shadow-lg">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2.5">
              <ShieldAlert className="h-5 w-5 text-amber-400" />
              <h2 className="text-lg font-semibold text-white">
                Черга підтвердження доп. задач ({pendingLogs.length})
              </h2>
            </div>
            <div className="flex items-center gap-2">
              <label className="text-xs text-slate-400">Підтверджує:</label>
              <input
                type="text"
                value={approverName}
                onChange={(event) => setApproverName(event.target.value)}
                className="rounded-lg border border-slate-700 bg-slate-950 px-3 py-1.5 text-sm text-white focus:border-emerald-500 focus:outline-none"
              />
            </div>
          </div>

          {pendingLogs.length === 0 ? (
            <div className="rounded-xl border border-dashed border-slate-700 bg-slate-950/60 p-6 text-center text-sm text-slate-400">
              Усі допоміжні задачі опрацьовано. Черга порожня.
            </div>
          ) : (
            <div className="space-y-2.5">
              {pendingLogs.map((log) => {
                const employee = employees.find((item) => item.id === log.employeeId);
                const task = auxiliaryTasks.find((item) => item.id === log.taskId);
                return (
                  <div
                    key={log.id}
                    className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-amber-500/30 bg-slate-950 px-4 py-3"
                  >
                    <div>
                      <div className="font-semibold text-white">
                        {employee
                          ? `${employee.fullName} (${employee.badgeCode})`
                          : `Працівник #${log.employeeId}`}
                      </div>
                      <div className="text-xs text-slate-400">
                        {task ? task.name : `Задача #${log.taskId}`} ·{" "}
                        <span className="font-semibold tabular-nums text-amber-300">
                          {log.durationMinutes.toFixed(1)} хв
                        </span>
                      </div>
                    </div>
                    <div className="flex items-center gap-2">
                      <button
                        type="button"
                        disabled={isBusy}
                        onClick={() => void handleDecision(log.id, true)}
                        className="flex items-center gap-1 rounded-lg bg-emerald-500 px-3 py-1.5 text-xs font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
                      >
                        <Check className="h-3.5 w-3.5" />
                        Підтвердити
                      </button>
                      <button
                        type="button"
                        disabled={isBusy}
                        onClick={() => void handleDecision(log.id, false)}
                        className="flex items-center gap-1 rounded-lg border border-rose-500/40 bg-rose-500/15 px-3 py-1.5 text-xs font-semibold text-rose-300 hover:bg-rose-500/25 disabled:opacity-50"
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

        <section className="overflow-hidden rounded-2xl border border-slate-800 bg-slate-900 shadow-lg">
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-800 px-5 py-4">
            <div className="flex items-center gap-2.5">
              <Coins className="h-5 w-5 text-emerald-400" />
              <div>
                <h2 className="text-lg font-semibold text-white">Розрахунок оплати за зміну</h2>
                {payroll && (
                  <div className="text-xs text-slate-400">
                    Політика: <span className="text-sky-300">{payroll.timeBoxPolicy}</span> · Авто-ліміт:{" "}
                    <span className="font-semibold tabular-nums text-white">
                      {payroll.allowedAutoAuxiliaryMinutes.toFixed(0)} хв
                    </span>
                  </div>
                )}
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              <label className="text-xs text-slate-400">Ставка / год:</label>
              <input
                type="number"
                min="0"
                step="1"
                value={hourlyRate}
                onChange={(event) => setHourlyRate(event.target.value)}
                className="w-24 rounded-lg border border-slate-700 bg-slate-950 px-3 py-1.5 text-sm tabular-nums text-white focus:border-emerald-500 focus:outline-none"
              />
              <button
                type="button"
                onClick={() => void loadPayroll()}
                className="flex items-center gap-1 rounded-lg border border-slate-700 bg-slate-800 px-3 py-1.5 text-xs font-medium text-slate-200 hover:bg-slate-700"
              >
                <RefreshCw className="h-3.5 w-3.5" />
                Оновити
              </button>
            </div>
          </div>

          {payrollError && (
            <div className="px-5 py-3 text-sm text-rose-300">{payrollError}</div>
          )}

          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="bg-slate-950/60 text-xs uppercase tracking-wider text-slate-400">
                <tr>
                  <th className="px-5 py-3">Робітник</th>
                  <th className="px-4 py-3 text-right">Заробл. год</th>
                  <th className="px-4 py-3 text-right">Виробн. год</th>
                  <th className="px-4 py-3 text-right">Доп. (підтв.)</th>
                  <th className="px-4 py-3 text-right">KPI коеф.</th>
                  <th className="px-5 py-3 text-right">Орієнт. нарахування</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800">
                {(payroll?.employees ?? []).map((item) => (
                  <tr key={item.employeeId} className="hover:bg-slate-800/40">
                    <td className="px-5 py-3">
                      <div className="font-medium text-white">{item.employeeName}</div>
                      <div className="font-mono text-xs text-slate-400">{item.badgeCode}</div>
                    </td>
                    <td className="px-4 py-3 text-right tabular-nums text-emerald-400">
                      {item.summary.earnedHours.toFixed(2)}
                    </td>
                    <td className="px-4 py-3 text-right tabular-nums text-slate-300">
                      {item.summary.productionHours.toFixed(2)}
                    </td>
                    <td className="px-4 py-3 text-right tabular-nums text-slate-300">
                      {(item.summary.approvedAuxiliaryHours * 60).toFixed(0)} хв
                    </td>
                    <td className="px-4 py-3 text-right font-semibold tabular-nums text-sky-300">
                      {item.summary.kpiMultiplier.toFixed(2)}x
                    </td>
                    <td className="px-5 py-3 text-right font-bold tabular-nums text-amber-300">
                      {item.estimatedPay !== null ? item.estimatedPay.toFixed(2) : "—"}
                    </td>
                  </tr>
                ))}
                {(!payroll || payroll.employees.length === 0) && (
                  <tr>
                    <td colSpan={6} className="px-5 py-8 text-center text-sm text-slate-500">
                      Немає активності за поточну зміну.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
        </section>

        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5 shadow-lg">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-2">
              <button
                type="button"
                onClick={() => setManagementTab("employee")}
                className={`rounded-lg px-3 py-1.5 text-sm font-medium ${
                  managementTab === "employee"
                    ? "bg-emerald-500 text-slate-950"
                    : "bg-slate-800 text-slate-300 hover:text-white"
                }`}
              >
                Новий робітник
              </button>
              <button
                type="button"
                onClick={() => setManagementTab("operation")}
                className={`rounded-lg px-3 py-1.5 text-sm font-medium ${
                  managementTab === "operation"
                    ? "bg-emerald-500 text-slate-950"
                    : "bg-slate-800 text-slate-300 hover:text-white"
                }`}
              >
                Нова операція
              </button>
              <button
                type="button"
                onClick={() => setManagementTab("pallet")}
                className={`rounded-lg px-3 py-1.5 text-sm font-medium ${
                  managementTab === "pallet"
                    ? "bg-emerald-500 text-slate-950"
                    : "bg-slate-800 text-slate-300 hover:text-white"
                }`}
              >
                Нова палета
              </button>
            </div>

            <button
              type="button"
              disabled={isBusy}
              onClick={() => void handleNextShift()}
              className="flex items-center gap-1.5 rounded-xl border border-amber-500/40 bg-amber-500/15 px-3.5 py-2 text-xs font-semibold text-amber-300 hover:bg-amber-500/25 disabled:opacity-50"
            >
              <RefreshCw className="h-3.5 w-3.5" />
              Перемкнути на наступну зміну
            </button>
          </div>

          {managementTab === "employee" && (
            <form
              onSubmit={(event) => void handleCreateEmployee(event)}
              className="grid gap-3 sm:grid-cols-4"
            >
              <input
                type="text"
                required
                placeholder="Бейдж (напр. EMP-099)"
                value={empBadge}
                onChange={(event) => setEmpBadge(event.target.value)}
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
              />
              <input
                type="text"
                required
                placeholder="ПІБ робітника"
                value={empName}
                onChange={(event) => setEmpName(event.target.value)}
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
              />
              <input
                type="text"
                placeholder="Посада"
                value={empRole}
                onChange={(event) => setEmpRole(event.target.value)}
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
              />
              <button
                type="submit"
                disabled={isBusy}
                className="flex items-center justify-center gap-1.5 rounded-xl bg-emerald-500 px-4 py-2 text-sm font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
              >
                <UserPlus className="h-4 w-4" />
                Додати + QR
              </button>
            </form>
          )}

          {managementTab === "operation" && (
            <form onSubmit={(event) => void handleCreateOperation(event)} className="space-y-3">
              <div className="grid gap-3 sm:grid-cols-4">
                <input
                  type="text"
                  required
                  placeholder="Код (напр. OP-SCREW)"
                  value={opCode}
                  onChange={(event) => setOpCode(event.target.value)}
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
                />
                <input
                  type="text"
                  required
                  placeholder="Назва операції"
                  value={opName}
                  onChange={(event) => setOpName(event.target.value)}
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
                />
                <input
                  type="number"
                  required
                  min="0.1"
                  step="0.1"
                  placeholder="Норма / год"
                  value={opNorm}
                  onChange={(event) => setOpNorm(event.target.value)}
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm tabular-nums text-white focus:border-emerald-500 focus:outline-none"
                />
                <input
                  type="number"
                  required
                  min="0.1"
                  step="0.1"
                  placeholder="Вага KPI"
                  value={opWeight}
                  onChange={(event) => setOpWeight(event.target.value)}
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm tabular-nums text-white focus:border-emerald-500 focus:outline-none"
                />
              </div>
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div className="flex items-center gap-4 text-xs text-slate-300">
                  <label className="flex items-center gap-2">
                    <input
                      type="checkbox"
                      checked={opIsPacking}
                      onChange={(event) => setOpIsPacking(event.target.checked)}
                      className="rounded border-slate-600 bg-slate-950 text-emerald-500"
                    />
                    Пакування (OP-PACK)
                  </label>
                  <label className="flex items-center gap-2">
                    <input
                      type="checkbox"
                      checked={opIsFinalSale}
                      onChange={(event) => setOpIsFinalSale(event.target.checked)}
                      className="rounded border-slate-600 bg-slate-950 text-emerald-500"
                    />
                    Фінальний продаж (OP-SOLD)
                  </label>
                </div>
                <button
                  type="submit"
                  disabled={isBusy}
                  className="flex items-center gap-1.5 rounded-xl bg-emerald-500 px-4 py-2 text-sm font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
                >
                  <Plus className="h-4 w-4" />
                  Додати операцію
                </button>
              </div>
            </form>
          )}

          {managementTab === "pallet" && (
            <form
              onSubmit={(event) => void handleCreatePallet(event)}
              className="grid gap-3 sm:grid-cols-4"
            >
              <input
                type="text"
                required
                placeholder="QR-код палети"
                value={palletQr}
                onChange={(event) => setPalletQr(event.target.value)}
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
              />
              <select
                value={palletProductId}
                onChange={(event) => setPalletProductId(event.target.value)}
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white focus:border-emerald-500 focus:outline-none"
              >
                {products.map((product) => (
                  <option key={product.id} value={String(product.id)}>
                    {product.sku} — {product.name}
                  </option>
                ))}
              </select>
              <input
                type="number"
                required
                min="1"
                step="1"
                placeholder="Кількість"
                value={palletQty}
                onChange={(event) => setPalletQty(event.target.value)}
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm tabular-nums text-white focus:border-emerald-500 focus:outline-none"
              />
              <button
                type="submit"
                disabled={isBusy}
                className="flex items-center justify-center gap-1.5 rounded-xl bg-emerald-500 px-4 py-2 text-sm font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
              >
                <Plus className="h-4 w-4" />
                Додати + QR
              </button>
            </form>
          )}
        </section>
      </div>

      {qrTarget && (
        <QrLabelModal
          target={qrTarget}
          labelSize={labelSize}
          printerConnected={printerState.connected}
          serverBtEnabled={serverBtEnabled}
          serverBtMac={serverBtMac}
          isBusy={isBusy}
          onClose={() => setQrTarget(null)}
          onPrintTspl={(tsplContent) => sendOrDownloadTspl(tsplContent, qrTarget.filename)}
          onPrintServerBt={(tsplContent) => sendViaServerBluetooth(tsplContent)}
          onRegenerate={
            qrTarget.kind === "employee"
              ? () => handleRegenerateQr(qrTarget.id)
              : undefined
          }
        />
      )}
    </>
  );
}
