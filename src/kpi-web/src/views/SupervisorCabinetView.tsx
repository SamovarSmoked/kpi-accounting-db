import { type FormEvent, useCallback, useEffect, useMemo, useState } from "react";
import {
  Check,
  Coins,
  Plus,
  RefreshCw,
  ShieldAlert,
  UserPlus,
  X
} from "lucide-react";
import { ApiRequestError, kpiApi } from "../api/kpiApi";
import type {
  AuxiliaryTask,
  AuxiliaryWorkLog,
  Employee,
  Product,
  ShiftPayrollResponse
} from "../types/kpi";

interface SupervisorCabinetViewProps {
  employees: Employee[];
  products: Product[];
  auxiliaryTasks: AuxiliaryTask[];
  auxiliaryLogs: AuxiliaryWorkLog[];
  refreshKey: number;
  onRefresh: () => Promise<void>;
}

type ManagementTab = "employee" | "operation" | "pallet";

export function SupervisorCabinetView({
  employees,
  products,
  auxiliaryTasks,
  auxiliaryLogs,
  refreshKey,
  onRefresh
}: SupervisorCabinetViewProps) {
  const [approverName, setApproverName] = useState("Майстер зміни");
  const [hourlyRate, setHourlyRate] = useState("150");
  const [payroll, setPayroll] = useState<ShiftPayrollResponse | null>(null);
  const [payrollError, setPayrollError] = useState<string | null>(null);
  const [actionMessage, setActionMessage] = useState<{ tone: "ok" | "err"; text: string } | null>(null);
  const [isBusy, setIsBusy] = useState(false);

  const [managementTab, setManagementTab] = useState<ManagementTab>("employee");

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

  const loadPayroll = useCallback(async () => {
    const parsedRate = Number(hourlyRate);
    try {
      const response = await kpiApi.getShiftPayroll(
        Number.isFinite(parsedRate) && parsedRate >= 0 ? parsedRate : undefined
      );
      setPayroll(response);
      setPayrollError(null);
    } catch (error) {
      setPayrollError(
        error instanceof ApiRequestError ? error.message : "Не вдалося завантажити розрахунок."
      );
    }
  }, [hourlyRate]);

  useEffect(() => {
    void loadPayroll();
  }, [loadPayroll, refreshKey]);

  const pendingLogs = useMemo(
    () => auxiliaryLogs.filter((log) => log.status === "pending_approval"),
    [auxiliaryLogs]
  );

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
      setActionMessage({
        tone: "err",
        text: error instanceof ApiRequestError ? error.message : "Помилка оновлення статусу."
      });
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
      setActionMessage({
        tone: "ok",
        text: `Додано працівника ${created.badgeCode} — ${created.fullName}.`
      });
      await onRefresh();
    } catch (error) {
      setActionMessage({
        tone: "err",
        text: error instanceof ApiRequestError ? error.message : "Не вдалося додати працівника."
      });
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
      setActionMessage({
        tone: "err",
        text: error instanceof ApiRequestError ? error.message : "Не вдалося додати операцію."
      });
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
      setActionMessage({ tone: "ok", text: `Додано палету ${created.qrCode}.` });
      await onRefresh();
    } catch (error) {
      setActionMessage({
        tone: "err",
        text: error instanceof ApiRequestError ? error.message : "Не вдалося додати палету."
      });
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
      setActionMessage({
        tone: "err",
        text: error instanceof ApiRequestError ? error.message : "Не вдалося перемкнути зміну."
      });
    } finally {
      setIsBusy(false);
    }
  };

  return (
    <div className="space-y-6">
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
                      {employee ? `${employee.fullName} (${employee.badgeCode})` : `Працівник #${log.employeeId}`}
                    </div>
                    <div className="text-xs text-slate-400">
                      {task ? task.name : `Задача #${log.taskId}`} ·{" "}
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
                    <div className="text-xs font-mono text-slate-400">{item.badgeCode}</div>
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
          <form onSubmit={(event) => void handleCreateEmployee(event)} className="grid gap-3 sm:grid-cols-4">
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
              Додати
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
          <form onSubmit={(event) => void handleCreatePallet(event)} className="grid gap-3 sm:grid-cols-4">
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
              Додати палету
            </button>
          </form>
        )}
      </section>
    </div>
  );
}
