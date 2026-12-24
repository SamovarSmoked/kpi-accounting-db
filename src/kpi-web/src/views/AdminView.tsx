import { type FormEvent, useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  ArrowDown,
  ArrowUp,
  BarChart3,
  Coins,
  Plus,
  Printer,
  RefreshCw,
  Route,
  ShieldCheck,
  SlidersHorizontal,
  UserPlus,
  Users,
  X
} from "lucide-react";
import { ApiRequestError, kpiApi, setRolePin } from "../api/kpiApi";
import { QrLabelModal, type QrLabelTarget } from "../components/QrLabelModal";
import { RolePinGate } from "../components/RolePinGate";
import { ShiftAnalyticsPanel } from "../components/ShiftAnalyticsPanel";
import { TsplPrinterControls } from "../components/TsplPrinterControls";
import { useTsplPrinter } from "../hooks/useTsplPrinter";
import type {
  AppRoute,
  Employee,
  FactoryProfile,
  Operation,
  Product,
  ProductRouteStep,
  ShiftAnalyticsResponse,
  ShiftPayrollResponse,
  SystemRole,
  WorkstationType
} from "../types/kpi";
import { buildEmployeeQrTarget } from "../utils/qrTargets";
import { tsplPrinterClient } from "../utils/tsplPrinter";

interface AdminViewProps {
  operations: Operation[];
  workstationTypes: WorkstationType[];
  products: Product[];
  productRoutes: ProductRouteStep[];
  refreshKey: number;
  isUnlocked: boolean;
  onUnlocked: () => void;
  onLocked: () => void;
  onRefresh: () => Promise<void>;
  onNavigate: (route: AppRoute) => void;
}

type AdminTab = "analytics" | "products" | "workstations" | "staff" | "system";

const SYSTEM_ROLE_LABELS: Record<SystemRole, string> = {
  worker: "Робітник",
  supervisor: "Майстер",
  admin: "Адмін",
  director: "Директор (резерв)"
};

export function AdminView({
  operations,
  workstationTypes,
  products,
  productRoutes,
  refreshKey,
  isUnlocked,
  onUnlocked,
  onLocked,
  onRefresh,
  onNavigate
}: AdminViewProps) {
  const [activeTab, setActiveTab] = useState<AdminTab>("analytics");
  const [employees, setEmployees] = useState<Employee[]>([]);
  const [factoryProfile, setFactoryProfile] = useState<FactoryProfile | null>(null);
  const [analytics, setAnalytics] = useState<ShiftAnalyticsResponse | null>(null);
  const [isLoadingAnalytics, setIsLoadingAnalytics] = useState(false);
  const [payroll, setPayroll] = useState<ShiftPayrollResponse | null>(null);
  const [hourlyRate, setHourlyRate] = useState("150");
  const [actionMessage, setActionMessage] = useState<{ tone: "ok" | "err"; text: string } | null>(null);
  const [isBusy, setIsBusy] = useState(false);
  const [qrTarget, setQrTarget] = useState<QrLabelTarget | null>(null);

  const [empBadge, setEmpBadge] = useState("");
  const [empName, setEmpName] = useState("");
  const [empRoleTitle, setEmpRoleTitle] = useState("Оператор");
  const [empSystemRole, setEmpSystemRole] = useState<SystemRole>("worker");

  const [wsCode, setWsCode] = useState("");
  const [wsName, setWsName] = useState("");

  const [opCode, setOpCode] = useState("");
  const [opName, setOpName] = useState("");
  const [opNorm, setOpNorm] = useState("20");
  const [opWeight, setOpWeight] = useState("1.0");
  const [opWorkstationTypeId, setOpWorkstationTypeId] = useState("");
  const [opIsPacking, setOpIsPacking] = useState(false);
  const [opIsFinalSale, setOpIsFinalSale] = useState(false);

  const [productSku, setProductSku] = useState("");
  const [productName, setProductName] = useState("");
  const [productUnitCost, setProductUnitCost] = useState("100");
  const [productSalePrice, setProductSalePrice] = useState("200");
  const [draftRouteOperationIds, setDraftRouteOperationIds] = useState<number[]>([]);
  const [routeOperationToAdd, setRouteOperationToAdd] = useState("");
  const [showInlineCustomOp, setShowInlineCustomOp] = useState(false);
  const [inlineOpCode, setInlineOpCode] = useState("");
  const [inlineOpName, setInlineOpName] = useState("");
  const [inlineOpNorm, setInlineOpNorm] = useState("20");
  const [inlineOpWsId, setInlineOpWsId] = useState("");
  const [priceDrafts, setPriceDrafts] = useState<Record<string, string>>({});
  const hourlyRateRef = useRef(hourlyRate);
  hourlyRateRef.current = hourlyRate;

  const handleAuthError = useCallback(
    (error: unknown): boolean => {
      if (error instanceof ApiRequestError && (error.statusCode === 401 || error.statusCode === 403)) {
        setRolePin("admin", null);
        setEmployees([]);
        setAnalytics(null);
        setPayroll(null);
        onLocked();
        return true;
      }
      return false;
    },
    [onLocked]
  );

  const printer = useTsplPrinter({
    role: "admin",
    onAuthError: handleAuthError,
    onMessage: setActionMessage,
    setBusy: setIsBusy
  });

  const loadEmployees = useCallback(async () => {
    if (!isUnlocked) {
      return;
    }
    try {
      const empData = await kpiApi.getSupervisorEmployees("admin");
      setEmployees(empData);
    } catch (error) {
      handleAuthError(error);
    }
  }, [isUnlocked, handleAuthError]);

  const loadFactoryProfile = useCallback(async () => {
    try {
      const profile = await kpiApi.getFactoryProfile();
      setFactoryProfile(profile);
    } catch {
      return;
    }
  }, []);

  const loadAnalytics = useCallback(async () => {
    if (!isUnlocked) {
      return;
    }
    setIsLoadingAnalytics(true);
    try {
      const analyticsData = await kpiApi.getShiftAnalytics("admin");
      setAnalytics(analyticsData);
    } catch (error) {
      handleAuthError(error);
    } finally {
      setIsLoadingAnalytics(false);
    }
  }, [isUnlocked, handleAuthError]);

  const loadPayroll = useCallback(async () => {
    if (!isUnlocked) {
      return;
    }
    try {
      const rateNumber = Number(hourlyRateRef.current);
      const validRate = Number.isFinite(rateNumber) && rateNumber >= 0 ? rateNumber : undefined;
      const payrollData = await kpiApi.getShiftPayroll(validRate);
      setPayroll(payrollData);
    } catch (error) {
      handleAuthError(error);
    }
  }, [isUnlocked, handleAuthError]);

  useEffect(() => {
    if (!isUnlocked) {
      return;
    }
    void loadEmployees();
    void loadFactoryProfile();
  }, [isUnlocked, loadEmployees, loadFactoryProfile]);

  useEffect(() => {
    if (!isUnlocked || activeTab !== "staff") {
      return;
    }
    void loadEmployees();
  }, [isUnlocked, activeTab, refreshKey, loadEmployees]);

  useEffect(() => {
    if (!isUnlocked || activeTab !== "analytics") {
      return;
    }
    void Promise.all([loadAnalytics(), loadPayroll()]);
  }, [isUnlocked, activeTab, refreshKey, loadAnalytics, loadPayroll]);

  const routesByProductId = useMemo(() => {
    const map = new Map<number, ProductRouteStep[]>();
    for (const step of productRoutes) {
      const list = map.get(step.productId) ?? [];
      list.push(step);
      map.set(step.productId, list);
    }
    return map;
  }, [productRoutes]);

  const activeOperations = useMemo(
    () => operations.filter((operation) => operation.isActive),
    [operations]
  );

  const availableOpsToAdd = useMemo(
    () => activeOperations.filter((op) => !draftRouteOperationIds.includes(op.id)),
    [activeOperations, draftRouteOperationIds]
  );

  const handleCreateEmployee = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!empBadge.trim() || !empName.trim()) {
      setActionMessage({ tone: "err", text: "Вкажіть бейдж та ПІБ працівника." });
      return;
    }
    setIsBusy(true);
    setActionMessage(null);
    try {
      const created = await kpiApi.createEmployee({
        badgeCode: empBadge.trim(),
        fullName: empName.trim(),
        defaultShiftId: null,
        roleTitle: empRoleTitle.trim() || "Оператор",
        systemRole: empSystemRole
      });
      setEmpBadge("");
      setEmpName("");
      setActionMessage({ tone: "ok", text: `Додано працівника ${created.fullName} (${created.badgeCode}).` });
      setQrTarget(buildEmployeeQrTarget(created));
      await loadEmployees();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Помилка додавання працівника.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleUpdateRole = async (employee: Employee, nextRole: SystemRole, isActive: boolean) => {
    setIsBusy(true);
    setActionMessage(null);
    try {
      await kpiApi.updateEmployeeRole(employee.id, {
        systemRole: nextRole,
        isActive,
        roleTitle: employee.roleTitle
      });
      setActionMessage({ tone: "ok", text: `Оновлено роль для ${employee.fullName}: ${SYSTEM_ROLE_LABELS[nextRole]}.` });
      await loadEmployees();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Не вдалося оновити роль.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleRegenerateQr = async (employeeId: number) => {
    setIsBusy(true);
    setActionMessage(null);
    try {
      const updated = await kpiApi.regenerateEmployeeQr(employeeId);
      setActionMessage({ tone: "ok", text: `QR-бейдж перевипущено для ${updated.fullName}.` });
      setQrTarget(buildEmployeeQrTarget(updated));
      await loadEmployees();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Помилка перевипуску QR.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleCreateWorkstationType = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!wsCode.trim() || !wsName.trim()) {
      setActionMessage({ tone: "err", text: "Вкажіть код та назву робочого місця." });
      return;
    }
    setIsBusy(true);
    setActionMessage(null);
    try {
      const created = await kpiApi.createWorkstationType({ code: wsCode.trim(), name: wsName.trim() });
      setWsCode("");
      setWsName("");
      setActionMessage({ tone: "ok", text: `Додано тип робочого місця ${created.code}.` });
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Помилка створення робочого місця.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleCreateOperation = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const norm = Number(opNorm);
    const weight = Number(opWeight);
    if (!opCode.trim() || !opName.trim() || !Number.isFinite(norm) || norm <= 0 || !Number.isFinite(weight) || weight <= 0) {
      setActionMessage({ tone: "err", text: "Вкажіть коректний код, назву, норму та вагу > 0." });
      return;
    }
    setIsBusy(true);
    setActionMessage(null);
    try {
      const created = await kpiApi.createOperation({
        code: opCode.trim(),
        name: opName.trim(),
        normPerHour: norm,
        kpiWeight: weight,
        isPacking: opIsPacking,
        isFinalSale: opIsFinalSale,
        workstationTypeId: opWorkstationTypeId ? Number(opWorkstationTypeId) : null
      });
      setOpCode("");
      setOpName("");
      setOpIsPacking(false);
      setOpIsFinalSale(false);
      setActionMessage({ tone: "ok", text: `Додано операцію ${created.code}.` });
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Помилка створення операції.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleCreateInlineOp = async () => {
    const norm = Number(inlineOpNorm);
    if (!inlineOpCode.trim() || !inlineOpName.trim() || !Number.isFinite(norm) || norm <= 0) {
      setActionMessage({ tone: "err", text: "Для нової операції вкажіть код, назву та норму > 0." });
      return;
    }
    setIsBusy(true);
    try {
      const created = await kpiApi.createOperation({
        code: inlineOpCode.trim(),
        name: inlineOpName.trim(),
        normPerHour: norm,
        kpiWeight: 1,
        isPacking: false,
        isFinalSale: false,
        workstationTypeId: inlineOpWsId ? Number(inlineOpWsId) : null
      });
      setDraftRouteOperationIds((prev) => [...prev, created.id]);
      setInlineOpCode("");
      setInlineOpName("");
      setShowInlineCustomOp(false);
      setActionMessage({ tone: "ok", text: `Додано етап ${created.code} до чернетки маршруту.` });
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Помилка додавання операції.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleCreateProduct = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const unitCost = Number(productUnitCost);
    const salePrice = Number(productSalePrice);
    if (!productSku.trim() || !productName.trim() || !Number.isFinite(unitCost) || unitCost < 0 || !Number.isFinite(salePrice) || salePrice < 0) {
      setActionMessage({ tone: "err", text: "Вкажіть SKU, назву, собівартість >= 0 та ціну >= 0." });
      return;
    }
    setIsBusy(true);
    setActionMessage(null);
    try {
      const routeSteps = draftRouteOperationIds.map((operationId, index) => ({
        operationId,
        stepOrder: (index + 1) * 10
      }));
      const created = await kpiApi.createProduct({
        sku: productSku.trim(),
        name: productName.trim(),
        unitCost,
        salePrice,
        routeSteps: routeSteps.length > 0 ? routeSteps : undefined
      });
      setProductSku("");
      setProductName("");
      setDraftRouteOperationIds([]);
      setActionMessage({
        tone: "ok",
        text: `Створено виріб ${created.product.sku} (${created.routeSteps.length} кроків маршруту).`
      });
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Помилка створення виробу.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const handleUpdatePrice = async (product: Product) => {
    const raw = priceDrafts[product.sku];
    const parsed = Number(raw);
    if (!Number.isFinite(parsed) || parsed < 0) {
      setActionMessage({ tone: "err", text: "Ціна має бути невід'ємним числом." });
      return;
    }
    setIsBusy(true);
    try {
      await kpiApi.updateProductPrice(product.sku, parsed);
      setActionMessage({ tone: "ok", text: `Оновлено ціну для ${product.sku}: ${parsed.toFixed(2)}` });
      await onRefresh();
    } catch (error) {
      if (!handleAuthError(error)) {
        const message = error instanceof ApiRequestError ? error.message : "Помилка оновлення ціни.";
        setActionMessage({ tone: "err", text: message });
      }
    } finally {
      setIsBusy(false);
    }
  };

  const moveDraftStep = (index: number, direction: -1 | 1) => {
    const nextIndex = index + direction;
    if (nextIndex < 0 || nextIndex >= draftRouteOperationIds.length) {
      return;
    }
    setDraftRouteOperationIds((prev) => {
      const copy = [...prev];
      const temp = copy[index];
      copy[index] = copy[nextIndex];
      copy[nextIndex] = temp;
      return copy;
    });
  };

  if (!isUnlocked) {
    return (
      <RolePinGate
        requiredRole="admin"
        title="Панель адміністратора"
        subtitle="Вироби, маршрути, ролі персоналу та аналітика зміни (прев'ю Директора)"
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
          {(
            [
              { id: "analytics", label: "Аналітика · Директор", icon: BarChart3 },
              { id: "products", label: "Вироби та маршрути", icon: Route },
              { id: "workstations", label: "Робочі місця та операції", icon: SlidersHorizontal },
              { id: "staff", label: "Персонал і ролі", icon: Users },
              { id: "system", label: "Принтер і система", icon: Printer }
            ] as Array<{ id: AdminTab; label: string; icon: typeof BarChart3 }>
          ).map((tab) => {
            const Icon = tab.icon;
            return (
              <button
                key={tab.id}
                type="button"
                onClick={() => setActiveTab(tab.id)}
                className={`flex items-center gap-1.5 rounded-lg px-3.5 py-2 text-sm font-medium transition ${
                  activeTab === tab.id
                    ? "bg-violet-500 text-white"
                    : "text-slate-300 hover:bg-slate-800 hover:text-white"
                }`}
              >
                <Icon className="h-4 w-4" />
                <span>{tab.label}</span>
              </button>
            );
          })}
        </div>

        <button
          type="button"
          disabled={isBusy}
          onClick={() => {
            void onRefresh();
          }}
          className="flex items-center gap-1.5 rounded-xl border border-slate-700 bg-slate-900 px-3.5 py-2 text-xs font-medium text-slate-200 hover:bg-slate-800"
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

      {activeTab === "analytics" && (
        <div className="space-y-6">
          <ShiftAnalyticsPanel
            analytics={analytics}
            isLoading={isLoadingAnalytics}
            showRevenue={true}
          />

          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-center gap-2">
                <Coins className="h-5 w-5 text-amber-400" />
                <h2 className="text-lg font-semibold text-white">Розрахунок оплати за зміну</h2>
              </div>
              <div className="flex items-center gap-2 text-xs">
                <span className="text-slate-400">Ставка / год:</span>
                <input
                  type="number"
                  min="0"
                  step="10"
                  value={hourlyRate}
                  onChange={(event) => setHourlyRate(event.target.value)}
                  className="w-24 rounded-lg border border-slate-700 bg-slate-950 px-2.5 py-1.5 text-right tabular-nums text-white"
                />
                <button
                  type="button"
                  onClick={() => void loadPayroll()}
                  className="rounded-lg bg-violet-500 px-3 py-1.5 font-semibold text-white hover:bg-violet-400"
                >
                  Перерахувати
                </button>
              </div>
            </div>

            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="bg-slate-950/60 text-xs uppercase tracking-wider text-slate-400">
                  <tr>
                    <th className="px-4 py-3">Працівник</th>
                    <th className="px-4 py-3 text-right">EarnedHours</th>
                    <th className="px-4 py-3 text-right">Ефективність</th>
                    <th className="px-4 py-3 text-right">Якість</th>
                    <th className="px-4 py-3 text-right">KPI множник</th>
                    <th className="px-4 py-3 text-right">Орієнт. оплата</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-800">
                  {(payroll?.employees ?? []).map((row) => (
                    <tr key={row.employeeId} className="hover:bg-slate-800/40">
                      <td className="px-4 py-3">
                        <div className="font-medium text-white">{row.employeeName}</div>
                        <div className="font-mono text-xs text-slate-400">{row.badgeCode}</div>
                      </td>
                      <td className="px-4 py-3 text-right tabular-nums text-emerald-300">
                        {row.summary.earnedHours.toFixed(2)}
                      </td>
                      <td className="px-4 py-3 text-right tabular-nums text-slate-200">
                        {(row.summary.shiftEfficiency * 100).toFixed(1)}%
                      </td>
                      <td className="px-4 py-3 text-right tabular-nums text-sky-300">
                        {(row.summary.qualityFactor * 100).toFixed(1)}%
                      </td>
                      <td className="px-4 py-3 text-right font-semibold tabular-nums text-white">
                        {row.summary.kpiMultiplier.toFixed(2)}x
                      </td>
                      <td className="px-4 py-3 text-right font-semibold tabular-nums text-amber-300">
                        {row.estimatedPay !== null ? row.estimatedPay.toFixed(2) : "—"}
                      </td>
                    </tr>
                  ))}
                  {(payroll?.employees ?? []).length === 0 && (
                    <tr>
                      <td colSpan={6} className="px-4 py-8 text-center text-slate-500">
                        За поточну зміну ще немає даних для розрахунку.
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      )}

      {activeTab === "products" && (
        <div className="space-y-6">
          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <h2 className="mb-4 text-lg font-semibold text-white">Новий виріб та маршрут</h2>
            <form onSubmit={(event) => void handleCreateProduct(event)} className="space-y-4">
              <div className="grid gap-3 sm:grid-cols-4">
                <input
                  type="text"
                  value={productSku}
                  onChange={(event) => setProductSku(event.target.value)}
                  placeholder="SKU (напр. DEV-MINI-1)"
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm font-mono text-white"
                />
                <input
                  type="text"
                  value={productName}
                  onChange={(event) => setProductName(event.target.value)}
                  placeholder="Назва виробу"
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm text-white"
                />
                <input
                  type="number"
                  min="0"
                  step="0.01"
                  value={productUnitCost}
                  onChange={(event) => setProductUnitCost(event.target.value)}
                  placeholder="Собівартість"
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm tabular-nums text-white"
                />
                <input
                  type="number"
                  min="0"
                  step="0.01"
                  value={productSalePrice}
                  onChange={(event) => setProductSalePrice(event.target.value)}
                  placeholder="Ціна продажу"
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3.5 py-2.5 text-sm tabular-nums text-white"
                />
              </div>

              <div className="rounded-xl border border-slate-800 bg-slate-950/60 p-4">
                <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
                  <div className="text-xs font-semibold uppercase tracking-wider text-slate-400">
                    Кроки маршруту ({draftRouteOperationIds.length}) — порожній = глобальний порядок
                  </div>
                  <button
                    type="button"
                    onClick={() => setShowInlineCustomOp((prev) => !prev)}
                    className="flex items-center gap-1 rounded-lg border border-violet-500/40 bg-violet-500/10 px-2.5 py-1 text-xs text-violet-200"
                  >
                    <Plus className="h-3.5 w-3.5" />
                    Кастомний етап
                  </button>
                </div>

                <div className="mb-3 flex flex-wrap gap-2">
                  <select
                    value={routeOperationToAdd}
                    onChange={(event) => setRouteOperationToAdd(event.target.value)}
                    className="min-w-56 flex-1 rounded-lg border border-slate-700 bg-slate-900 px-3 py-2 text-sm text-white"
                  >
                    <option value="">Оберіть готову операцію...</option>
                    {availableOpsToAdd.map((op) => (
                      <option key={op.id} value={String(op.id)}>
                        {op.code} — {op.name}
                      </option>
                    ))}
                  </select>
                  <button
                    type="button"
                    onClick={() => {
                      const id = Number(routeOperationToAdd);
                      if (id > 0 && !draftRouteOperationIds.includes(id)) {
                        setDraftRouteOperationIds((prev) => [...prev, id]);
                        setRouteOperationToAdd("");
                      }
                    }}
                    className="rounded-lg bg-slate-800 px-4 py-2 text-xs font-semibold text-white hover:bg-slate-700"
                  >
                    Додати крок
                  </button>
                </div>

                {showInlineCustomOp && (
                  <div className="mb-3 grid gap-2 rounded-lg border border-violet-500/30 bg-violet-500/5 p-3 sm:grid-cols-5">
                    <input
                      type="text"
                      value={inlineOpCode}
                      onChange={(event) => setInlineOpCode(event.target.value)}
                      placeholder="OP-LASER"
                      className="rounded-lg border border-slate-700 bg-slate-950 px-2.5 py-1.5 text-xs font-mono text-white"
                    />
                    <input
                      type="text"
                      value={inlineOpName}
                      onChange={(event) => setInlineOpName(event.target.value)}
                      placeholder="Назва етапу"
                      className="rounded-lg border border-slate-700 bg-slate-950 px-2.5 py-1.5 text-xs text-white"
                    />
                    <input
                      type="number"
                      min="1"
                      value={inlineOpNorm}
                      onChange={(event) => setInlineOpNorm(event.target.value)}
                      placeholder="Норма/год"
                      className="rounded-lg border border-slate-700 bg-slate-950 px-2.5 py-1.5 text-xs tabular-nums text-white"
                    />
                    <select
                      value={inlineOpWsId}
                      onChange={(event) => setInlineOpWsId(event.target.value)}
                      className="rounded-lg border border-slate-700 bg-slate-950 px-2.5 py-1.5 text-xs text-white"
                    >
                      <option value="">Без прив'язки</option>
                      {workstationTypes.map((ws) => (
                        <option key={ws.id} value={String(ws.id)}>
                          {ws.code}
                        </option>
                      ))}
                    </select>
                    <button
                      type="button"
                      disabled={isBusy}
                      onClick={() => void handleCreateInlineOp()}
                      className="rounded-lg bg-violet-500 px-3 py-1.5 text-xs font-semibold text-white hover:bg-violet-400"
                    >
                      Створити + додати
                    </button>
                  </div>
                )}

                <div className="space-y-2">
                  {draftRouteOperationIds.map((operationId, index) => {
                    const op = operations.find((item) => item.id === operationId);
                    if (!op) {
                      return null;
                    }
                    return (
                      <div
                        key={operationId}
                        className="flex items-center justify-between gap-2 rounded-lg border border-slate-800 bg-slate-900 px-3 py-2 text-sm"
                      >
                        <div>
                          <span className="mr-2 font-mono text-xs text-violet-300">
                            #{(index + 1) * 10}
                          </span>
                          <span className="font-medium text-white">{op.name}</span>{" "}
                          <span className="font-mono text-xs text-slate-400">({op.code})</span>
                        </div>
                        <div className="flex items-center gap-1">
                          <button
                            type="button"
                            onClick={() => moveDraftStep(index, -1)}
                            className="rounded p-1 text-slate-400 hover:bg-slate-800 hover:text-white"
                          >
                            <ArrowUp className="h-3.5 w-3.5" />
                          </button>
                          <button
                            type="button"
                            onClick={() => moveDraftStep(index, 1)}
                            className="rounded p-1 text-slate-400 hover:bg-slate-800 hover:text-white"
                          >
                            <ArrowDown className="h-3.5 w-3.5" />
                          </button>
                          <button
                            type="button"
                            onClick={() =>
                              setDraftRouteOperationIds((prev) =>
                                prev.filter((item) => item !== operationId)
                              )
                            }
                            className="rounded p-1 text-rose-400 hover:bg-rose-500/20"
                          >
                            <X className="h-3.5 w-3.5" />
                          </button>
                        </div>
                      </div>
                    );
                  })}
                </div>
              </div>

              <button
                type="submit"
                disabled={isBusy}
                className="rounded-xl bg-emerald-500 px-5 py-2.5 text-sm font-semibold text-slate-950 hover:bg-emerald-400 disabled:opacity-50"
              >
                Створити виріб
              </button>
            </form>
          </section>

          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <h2 className="mb-4 text-lg font-semibold text-white">Вироби та їх маршрути</h2>
            <div className="space-y-3">
              {products.map((product) => {
                const steps = (routesByProductId.get(product.id) ?? []).sort(
                  (left, right) => left.stepOrder - right.stepOrder
                );
                return (
                  <div
                    key={product.id}
                    className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-slate-800 bg-slate-950 p-4"
                  >
                    <div className="min-w-0 flex-1">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="font-mono text-sm font-semibold text-emerald-300">
                          {product.sku}
                        </span>
                        <span className="font-semibold text-white">{product.name}</span>
                      </div>
                      <div className="mt-1.5 flex flex-wrap gap-1.5 text-xs">
                        {steps.length === 0 ? (
                          <span className="rounded bg-slate-800 px-2 py-0.5 text-slate-400">
                            Глобальний порядок операцій
                          </span>
                        ) : (
                          steps.map((step) => (
                            <span
                              key={step.id}
                              className="rounded border border-violet-500/30 bg-violet-500/10 px-2 py-0.5 font-mono text-violet-200"
                            >
                              {step.stepOrder}: {step.operationCode}
                            </span>
                          ))
                        )}
                      </div>
                    </div>

                    <div className="flex items-center gap-2 text-xs">
                      <span className="text-slate-400">Ціна:</span>
                      <input
                        type="number"
                        min="0"
                        step="0.01"
                        value={priceDrafts[product.sku] ?? String(product.salePrice)}
                        onChange={(event) =>
                          setPriceDrafts((prev) => ({
                            ...prev,
                            [product.sku]: event.target.value
                          }))
                        }
                        className="w-24 rounded-lg border border-slate-700 bg-slate-900 px-2 py-1.5 text-right tabular-nums text-white"
                      />
                      <button
                        type="button"
                        disabled={isBusy}
                        onClick={() => void handleUpdatePrice(product)}
                        className="rounded-lg bg-slate-800 px-3 py-1.5 font-medium text-white hover:bg-slate-700"
                      >
                        Зберегти
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>
          </section>
        </div>
      )}

      {activeTab === "workstations" && (
        <div className="grid gap-6 lg:grid-cols-2">
          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <h2 className="mb-4 text-lg font-semibold text-white">Типи робочих місць</h2>
            <form onSubmit={(event) => void handleCreateWorkstationType(event)} className="mb-4 grid gap-2 sm:grid-cols-3">
              <input
                type="text"
                value={wsCode}
                onChange={(event) => setWsCode(event.target.value)}
                placeholder="WS-LASER"
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm font-mono text-white"
              />
              <input
                type="text"
                value={wsName}
                onChange={(event) => setWsName(event.target.value)}
                placeholder="Назва дільниці"
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white"
              />
              <button
                type="submit"
                disabled={isBusy}
                className="rounded-xl bg-emerald-500 px-4 py-2 text-sm font-semibold text-slate-950 hover:bg-emerald-400"
              >
                Додати
              </button>
            </form>

            <div className="space-y-2">
              {workstationTypes.map((ws) => (
                <div
                  key={ws.id}
                  className="flex items-center justify-between rounded-xl border border-slate-800 bg-slate-950 px-4 py-3 text-sm"
                >
                  <div>
                    <span className="font-mono font-semibold text-sky-300">{ws.code}</span>{" "}
                    <span className="text-white">{ws.name}</span>
                  </div>
                  <span className="text-xs text-emerald-400">
                    {ws.isActive ? "Активно" : "Вимкнено"}
                  </span>
                </div>
              ))}
            </div>
          </section>

          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <h2 className="mb-4 text-lg font-semibold text-white">Операції</h2>
            <form onSubmit={(event) => void handleCreateOperation(event)} className="mb-4 space-y-2">
              <div className="grid gap-2 sm:grid-cols-2">
                <input
                  type="text"
                  value={opCode}
                  onChange={(event) => setOpCode(event.target.value)}
                  placeholder="OP-COAT"
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm font-mono text-white"
                />
                <input
                  type="text"
                  value={opName}
                  onChange={(event) => setOpName(event.target.value)}
                  placeholder="Назва операції"
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white"
                />
              </div>
              <div className="grid gap-2 sm:grid-cols-3">
                <input
                  type="number"
                  min="1"
                  step="1"
                  value={opNorm}
                  onChange={(event) => setOpNorm(event.target.value)}
                  placeholder="Норма/год"
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm tabular-nums text-white"
                />
                <input
                  type="number"
                  min="0.1"
                  step="0.1"
                  value={opWeight}
                  onChange={(event) => setOpWeight(event.target.value)}
                  placeholder="Вага"
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm tabular-nums text-white"
                />
                <select
                  value={opWorkstationTypeId}
                  onChange={(event) => setOpWorkstationTypeId(event.target.value)}
                  className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2 text-sm text-white"
                >
                  <option value="">Без робочого місця</option>
                  {workstationTypes.map((ws) => (
                    <option key={ws.id} value={String(ws.id)}>
                      {ws.code}
                    </option>
                  ))}
                </select>
              </div>
              <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-slate-300">
                <div className="flex items-center gap-4">
                  <label className="flex items-center gap-1.5">
                    <input
                      type="checkbox"
                      checked={opIsPacking}
                      onChange={(event) => setOpIsPacking(event.target.checked)}
                    />
                    Пакування
                  </label>
                  <label className="flex items-center gap-1.5">
                    <input
                      type="checkbox"
                      checked={opIsFinalSale}
                      onChange={(event) => setOpIsFinalSale(event.target.checked)}
                    />
                    Фінальне відвантаження
                  </label>
                </div>
                <button
                  type="submit"
                  disabled={isBusy}
                  className="rounded-xl bg-emerald-500 px-4 py-2 text-sm font-semibold text-slate-950 hover:bg-emerald-400"
                >
                  Додати операцію
                </button>
              </div>
            </form>

            <div className="max-h-72 space-y-2 overflow-y-auto pr-1">
              {operations.map((op) => (
                <div
                  key={op.id}
                  className="flex items-center justify-between rounded-xl border border-slate-800 bg-slate-950 px-4 py-2.5 text-sm"
                >
                  <div>
                    <span className="font-mono text-xs text-violet-300">{op.sequenceOrder}</span>{" "}
                    <span className="font-mono font-semibold text-white">{op.code}</span>{" "}
                    <span className="text-slate-300">{op.name}</span>
                  </div>
                  <span className="text-xs tabular-nums text-slate-400">
                    {op.normPerHour}/год
                  </span>
                </div>
              ))}
            </div>
          </section>
        </div>
      )}

      {activeTab === "staff" && (
        <div className="space-y-6">
          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <div className="mb-4 flex items-center gap-2">
              <UserPlus className="h-5 w-5 text-emerald-400" />
              <h2 className="text-lg font-semibold text-white">Додати працівника</h2>
            </div>
            <form onSubmit={(event) => void handleCreateEmployee(event)} className="grid gap-3 sm:grid-cols-5">
              <input
                type="text"
                value={empBadge}
                onChange={(event) => setEmpBadge(event.target.value)}
                placeholder="EMP-301"
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2.5 text-sm font-mono text-white"
              />
              <input
                type="text"
                value={empName}
                onChange={(event) => setEmpName(event.target.value)}
                placeholder="ПІБ"
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2.5 text-sm text-white"
              />
              <input
                type="text"
                value={empRoleTitle}
                onChange={(event) => setEmpRoleTitle(event.target.value)}
                placeholder="Посада"
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2.5 text-sm text-white"
              />
              <select
                value={empSystemRole}
                onChange={(event) => setEmpSystemRole(event.target.value as SystemRole)}
                className="rounded-xl border border-slate-700 bg-slate-950 px-3 py-2.5 text-sm text-white"
              >
                {(Object.keys(SYSTEM_ROLE_LABELS) as SystemRole[]).map((role) => (
                  <option key={role} value={role}>
                    {SYSTEM_ROLE_LABELS[role]}
                  </option>
                ))}
              </select>
              <button
                type="submit"
                disabled={isBusy}
                className="rounded-xl bg-emerald-500 px-4 py-2.5 text-sm font-semibold text-slate-950 hover:bg-emerald-400"
              >
                Створити
              </button>
            </form>
          </section>

          <section className="overflow-hidden rounded-2xl border border-slate-800 bg-slate-900">
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="bg-slate-950/60 text-xs uppercase tracking-wider text-slate-400">
                  <tr>
                    <th className="px-4 py-3">Працівник</th>
                    <th className="px-4 py-3">Посада</th>
                    <th className="px-4 py-3">Системна роль</th>
                    <th className="px-4 py-3">Статус</th>
                    <th className="px-4 py-3 text-right">QR-бейдж</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-800">
                  {employees.map((employee) => (
                    <tr key={employee.id} className="hover:bg-slate-800/40">
                      <td className="px-4 py-3">
                        <div className="font-semibold text-white">{employee.fullName}</div>
                        <div className="font-mono text-xs text-slate-400">{employee.badgeCode}</div>
                      </td>
                      <td className="px-4 py-3 text-slate-300">{employee.roleTitle}</td>
                      <td className="px-4 py-3">
                        <select
                          value={employee.systemRole}
                          disabled={isBusy}
                          onChange={(event) =>
                            void handleUpdateRole(
                              employee,
                              event.target.value as SystemRole,
                              employee.isActive
                            )
                          }
                          className="rounded-lg border border-slate-700 bg-slate-950 px-2.5 py-1 text-xs text-white"
                        >
                          {(Object.keys(SYSTEM_ROLE_LABELS) as SystemRole[]).map((role) => (
                            <option key={role} value={role}>
                              {SYSTEM_ROLE_LABELS[role]}
                            </option>
                          ))}
                        </select>
                      </td>
                      <td className="px-4 py-3">
                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() =>
                            void handleUpdateRole(employee, employee.systemRole, !employee.isActive)
                          }
                          className={`rounded-md px-2.5 py-1 text-xs font-medium ${
                            employee.isActive
                              ? "bg-emerald-500/15 text-emerald-300"
                              : "bg-rose-500/15 text-rose-300"
                          }`}
                        >
                          {employee.isActive ? "Активний" : "Заблокований"}
                        </button>
                      </td>
                      <td className="px-4 py-3 text-right">
                        <div className="flex justify-end gap-2">
                          <button
                            type="button"
                            onClick={() => setQrTarget(buildEmployeeQrTarget(employee))}
                            className="rounded-lg bg-slate-800 px-3 py-1.5 text-xs font-medium text-white hover:bg-slate-700"
                          >
                            Показати QR
                          </button>
                          <button
                            type="button"
                            disabled={isBusy}
                            onClick={() => void handleRegenerateQr(employee.id)}
                            className="rounded-lg border border-amber-500/40 bg-amber-500/10 px-3 py-1.5 text-xs font-medium text-amber-200 hover:bg-amber-500/20"
                          >
                            Перевипустити
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      )}

      {activeTab === "system" && (
        <div className="space-y-6">
          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-center gap-2">
                <ShieldCheck className="h-5 w-5 text-violet-400" />
                <h2 className="text-lg font-semibold text-white">Профіль виробництва та політики</h2>
              </div>
              <div className="flex items-center gap-2">
                {factoryProfile && (
                  <span className="rounded-lg border border-violet-500/40 bg-violet-500/10 px-3 py-1 font-mono text-xs font-semibold text-violet-200">
                    {factoryProfile.presetName}
                  </span>
                )}
                <span className="rounded-lg bg-slate-800 px-2.5 py-1 text-xs text-slate-300">
                  Лише перегляд
                </span>
              </div>
            </div>

            {factoryProfile ? (
              <div className="space-y-4">
                <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
                  {[
                    { label: "Оплата праці", value: factoryProfile.payPolicy },
                    { label: "Робочий час зміни", value: factoryProfile.shiftTimePolicy },
                    { label: "Облік браку", value: factoryProfile.defectPolicy },
                    { label: "Рух палет", value: factoryProfile.palletFlowPolicy },
                    { label: "Правила сканів", value: factoryProfile.scanRulePolicy }
                  ].map((item) => (
                    <div
                      key={item.label}
                      className="rounded-xl border border-slate-800 bg-slate-950/70 p-3"
                    >
                      <div className="text-[11px] uppercase tracking-wider text-slate-400">
                        {item.label}
                      </div>
                      <div className="mt-1 truncate font-mono text-xs font-semibold text-white">
                        {item.value}
                      </div>
                    </div>
                  ))}
                </div>

                <div className="flex flex-wrap gap-2">
                  {[
                    { label: "Rework", enabled: factoryProfile.enableRework },
                    { label: "Часткові скани", enabled: factoryProfile.allowPartialPalletScans },
                    { label: "Причина браку", enabled: factoryProfile.requireDefectReason },
                    { label: "Check-in/out", enabled: factoryProfile.enablePersonalCheckIn },
                    { label: "Andon простій", enabled: factoryProfile.enableShopDowntime },
                    { label: "Сторно", enabled: factoryProfile.enableScanReversal }
                  ].map((cap) => (
                    <span
                      key={cap.label}
                      className={`rounded-lg border px-3 py-1 text-xs font-medium ${
                        cap.enabled
                          ? "border-emerald-500/40 bg-emerald-500/10 text-emerald-300"
                          : "border-slate-800 bg-slate-950 text-slate-500"
                      }`}
                    >
                      {cap.label}: {cap.enabled ? "увімкнено" : "вимкнено"}
                    </span>
                  ))}
                </div>
              </div>
            ) : (
              <div className="rounded-xl border border-dashed border-slate-800 bg-slate-950/60 py-5 text-center text-sm text-slate-400">
                Завантаження активного профілю...
              </div>
            )}

            <p className="mt-4 rounded-xl border border-slate-800 bg-slate-950/60 px-3.5 py-2.5 text-xs text-slate-400">
              Профіль та політики налаштовує технічний спеціаліст у appsettings.json або Policies/Custom/.
            </p>
          </section>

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
            onTestServerBt={() => void printer.testServerBt("KPI ADMIN", "PLT-TEST-ADMIN")}
            onConnectBle={() => void printer.connectBle()}
            onConnectSerial={() => void printer.connectSerial()}
            onDisconnectPrinter={() => void printer.disconnectPrinter()}
          />

          <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
            <h2 className="mb-3 text-lg font-semibold text-white">Швидкий перехід між екранами</h2>
            <div className="grid gap-3 sm:grid-cols-3">
              <button
                type="button"
                onClick={() => onNavigate("kiosk")}
                className="rounded-xl border border-emerald-500/40 bg-emerald-500/10 p-4 text-left hover:bg-emerald-500/20"
              >
                <div className="font-semibold text-emerald-300">/kiosk — Термінал робітника</div>
                <div className="mt-1 text-xs text-slate-400">
                  Повноекранний спрощений режим «2 піки»
                </div>
              </button>
              <button
                type="button"
                onClick={() => onNavigate("supervisor")}
                className="rounded-xl border border-sky-500/40 bg-sky-500/10 p-4 text-left hover:bg-sky-500/20"
              >
                <div className="font-semibold text-sky-300">/supervisor — Кабінет майстра</div>
                <div className="mt-1 text-xs text-slate-400">
                  Зміни, підтвердження, палети і друк QR
                </div>
              </button>
              <button
                type="button"
                onClick={() => onNavigate("tv")}
                className="rounded-xl border border-slate-700 bg-slate-950 p-4 text-left hover:bg-slate-800"
              >
                <div className="font-semibold text-white">/tv — Табло цеху</div>
                <div className="mt-1 text-xs text-slate-400">
                  Публічний монітор прогресу зміни
                </div>
              </button>
            </div>
          </section>
        </div>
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
          onRegenerate={
            qrTarget.kind === "employee"
              ? () => handleRegenerateQr(qrTarget.id)
              : undefined
          }
        />
      )}
    </div>
  );
}
