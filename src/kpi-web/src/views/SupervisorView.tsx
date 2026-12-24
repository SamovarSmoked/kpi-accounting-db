import { type FormEvent, useCallback, useEffect, useMemo, useState } from "react";
import {
  Activity,
  Check,
  Printer,
  QrCode,
  RefreshCw,
  ShieldAlert,
  X
} from "lucide-react";
import { QRCodeSVG } from "qrcode.react";
import { ApiRequestError, kpiApi, setRolePin } from "../api/kpiApi";
import { QrLabelModal, type QrLabelTarget } from "../components/QrLabelModal";
import { RolePinGate } from "../components/RolePinGate";
import { ShiftAnalyticsPanel } from "../components/ShiftAnalyticsPanel";
import { TsplPrinterControls } from "../components/TsplPrinterControls";
import type {
  AuxiliaryTask,
  AuxiliaryWorkLog,
  Employee,
  Pallet,
  Product,
  Shift,
  ShiftAnalyticsResponse
} from "../types/kpi";
import {
  buildTsplLabel,
  type LabelSizePreset,
  type PrinterTransport,
  tsplPrinterClient
} from "../utils/tsplPrinter";

interface SupervisorViewProps {
  activeShift: Shift | null;
  pallets: Pallet[];
  products: Product[];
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
    subtitle: product ? `${product.sku} · ${pallet.plannedQty} шт.` : `${pallet.plannedQty} шт.`,
    qrPayload: pallet.qrCode,
    filename: `pallet-${pallet.qrCode.toLowerCase()}.tspl`
  };
}

export function SupervisorView({
  activeShift,
  pallets,
  products,
  auxiliaryTasks,
  auxiliaryLogs,
  refreshKey,
  isUnlocked,
  onUnlocked,
  onLocked,
  onRefresh
}: SupervisorViewProps) {
  const [activeTab, setActiveTab] = useState<SupervisorTab>("shift");
  const [employees, setEmployees] = useState<Employee[]>([]);
  const [analytics, setAnalytics] = useState<ShiftAnalyticsResponse | null>(null);
  const [isLoadingAnalytics, setIsLoadingAnalytics] = useState(false);

  const [approverName, setApproverName] = useState("Майстер зміни");
  const [actionMessage, setActionMessage] = useState<{ tone: "ok" | "err"; text: string } | null>(null);
  const [isBusy, setIsBusy] = useState(false);

  const [palletQr, setPalletQr] = useState("");
  const [palletProductId, setPalletProductId] = useState<string>("");
  const [palletQty, setPalletQty] = useState("20");
  const [qrTab, setQrTab] = useState<QrCatalogTab>("pallets");
  const [qrSearch, setQrSearch] = useState("");
  const [qrTarget, setQrTarget] = useState<QrLabelTarget | null>(null);

  const [labelSize, setLabelSize] = useState<LabelSizePreset>("30x20");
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
        onLocked();
        return true;
      }
      return false;
    },
    [onLocked]
  );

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

  useEffect(() => {
    if (!isUnlocked) {
      return;
    }
    void loadEmployees();
    void loadAnalytics();
  }, [isUnlocked, refreshKey, loadEmployees, loadAnalytics]);

  useEffect(() => {
    let cancelled = false;
    void kpiApi
      .getTsplPrinterStatus()
      .then((status) => {
        if (cancelled) {
          return;
        }
        setServerRfcommSupported(status.serverRfcommSupported);
        if (!serverBtMac && status.defaultBluetoothMac) {
          setServerBtMac(status.defaultBluetoothMac);
        }
      })
      .catch(() => undefined);

    return () => {
      cancelled = true;
    };
  }, [serverBtMac]);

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

  const sendTsplServerBt = async (tsplContent: string, labelName: string) => {
    const trimmedMac = serverBtMac.trim();
    if (trimmedMac.length < 12) {
      setActionMessage({ tone: "err", text: "Вкажіть MAC-адресу Bluetooth-принтера." });
      return;
    }
    const result = await kpiApi.printTsplViaServer(trimmedMac, tsplContent, "supervisor");
    setActionMessage({
      tone: "ok",
      text: `Надіслано через BT (${result.bluetoothMac}): ${labelName} (${result.bytesSent} байт).`
    });
  };

  const handlePrintTarget = async (target: QrLabelTarget) => {
    const tspl = buildTsplLabel({
      title: target.title,
      subtitle: target.subtitle,
      qrPayload: target.qrPayload,
      size: labelSize
    });
    setIsBusy(true);
    try {
      if (serverRfcommSupported && serverBtEnabled && serverBtMac.trim().length >= 12) {
        await sendTsplServerBt(tspl, target.title);
      } else {
        await tsplPrinterClient.printRawTspl(tspl);
        setActionMessage({ tone: "ok", text: `Надруковано: ${target.title}` });
      }
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof Error ? error.message : "Помилка друку TSPL.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleTestServerBt = async () => {
    setIsBusy(true);
    try {
      const sample = buildTsplLabel({
        title: "KPI TEST",
        subtitle: "30x20 mm",
        qrPayload: "PLT-TEST-0001",
        size: labelSize
      });
      await sendTsplServerBt(sample, "Тестова етикетка");
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof Error ? error.message : "Помилка тестового друку.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleConnectBle = async () => {
    setIsBusy(true);
    try {
      await tsplPrinterClient.connectBluetooth();
      setPrinterState(tsplPrinterClient.getStatus());
      setActionMessage({ tone: "ok", text: "Web Bluetooth принтер підключено." });
    } catch (error) {
      setActionMessage({ tone: "err", text: error instanceof Error ? error.message : "Помилка BLE." });
    } finally {
      setIsBusy(false);
    }
  };

  const handleConnectSerial = async () => {
    setIsBusy(true);
    try {
      await tsplPrinterClient.connectSerial();
      setPrinterState(tsplPrinterClient.getStatus());
      setActionMessage({ tone: "ok", text: "Serial / COM принтер підключено." });
    } catch (error) {
      setActionMessage({ tone: "err", text: error instanceof Error ? error.message : "Помилка Serial." });
    } finally {
      setIsBusy(false);
    }
  };

  const handleDisconnectPrinter = async () => {
    await tsplPrinterClient.disconnect();
    setPrinterState(tsplPrinterClient.getStatus());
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
      if (autoPrintOnCreate) {
        const canServerBt = serverRfcommSupported && serverBtEnabled && serverBtMac.trim().length >= 12;
        if (canServerBt || printerState.connected) {
          await handlePrintTarget(target);
        }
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
            void loadAnalytics();
            void loadEmployees();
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
        </div>
      )}

      {activeTab === "pallets" && (
        <div className="space-y-6">
          <TsplPrinterControls
            labelSize={labelSize}
            onChangeLabelSize={setLabelSize}
            autoPrintOnCreate={autoPrintOnCreate}
            onChangeAutoPrint={setAutoPrintOnCreate}
            serverRfcommSupported={serverRfcommSupported}
            serverBtEnabled={serverBtEnabled}
            onChangeServerBtEnabled={(checked) => {
              setServerBtEnabled(checked);
              try {
                window.localStorage.setItem("kpi.serverBtEnabled", String(checked));
              } catch {
                return;
              }
            }}
            serverBtMac={serverBtMac}
            onChangeServerBtMac={(value) => {
              setServerBtMac(value);
              try {
                window.localStorage.setItem("kpi.serverBtMac", value);
              } catch {
                return;
              }
            }}
            printerState={printerState}
            isBusy={isBusy}
            onTestServerBt={() => void handleTestServerBt()}
            onConnectBle={() => void handleConnectBle()}
            onConnectSerial={() => void handleConnectSerial()}
            onDisconnectPrinter={() => void handleDisconnectPrinter()}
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
          labelSize={labelSize}
          printerConnected={printerState.connected}
          serverBtEnabled={serverRfcommSupported && serverBtEnabled}
          serverBtMac={serverBtMac}
          isBusy={isBusy}
          onClose={() => setQrTarget(null)}
          onPrintTspl={(tspl) => tsplPrinterClient.printRawTspl(tspl)}
          onPrintServerBt={(tspl) => sendTsplServerBt(tspl, qrTarget.title)}
        />
      )}
    </div>
  );
}
