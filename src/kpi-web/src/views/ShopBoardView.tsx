import { useMemo } from "react";
import { Activity, AlertOctagon, DollarSign, PackageCheck, Users } from "lucide-react";
import type { BoardRowDto, EmployeePayrollRowDto, SalesSummary, Shift } from "../types/kpi";

interface ShopBoardViewProps {
  activeShift: Shift | null;
  rows: BoardRowDto[];
  salesSummary: SalesSummary | null;
  employeeSummaries: EmployeePayrollRowDto[];
}

function getMultiplierClass(multiplier: number): string {
  if (multiplier >= 1.15) {
    return "bg-emerald-500/20 text-emerald-300 border-emerald-500/40";
  }
  if (multiplier >= 0.95) {
    return "bg-sky-500/20 text-sky-300 border-sky-500/40";
  }
  return "bg-amber-500/20 text-amber-300 border-amber-500/40";
}

function formatTime(isoString: string): string {
  const date = new Date(isoString);
  return date.toLocaleTimeString("uk-UA", {
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit"
  });
}

export function ShopBoardView({
  activeShift,
  rows,
  salesSummary,
  employeeSummaries
}: ShopBoardViewProps) {
  const totals = useMemo(() => {
    const goodQty = rows.reduce((acc, row) => acc + row.goodQty, 0);
    const defectQty = rows.reduce((acc, row) => acc + row.defectQty, 0);
    const avgEfficiency =
      employeeSummaries.length > 0
        ? employeeSummaries.reduce((acc, item) => acc + item.summary.shiftEfficiency, 0) /
          employeeSummaries.length
        : 0;
    return { goodQty, defectQty, avgEfficiency };
  }, [rows, employeeSummaries]);

  const sortedSummaries = useMemo(
    () =>
      [...employeeSummaries].sort(
        (left, right) => right.summary.kpiMultiplier - left.summary.kpiMultiplier
      ),
    [employeeSummaries]
  );

  return (
    <div className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
        <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Активна зміна</span>
            <Activity className="h-4 w-4 text-emerald-400" />
          </div>
          <div className="mt-2 text-lg font-bold text-white">
            {activeShift ? activeShift.name : "—"}
          </div>
        </div>
        <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Активних робітників</span>
            <Users className="h-4 w-4 text-sky-400" />
          </div>
          <div className="mt-2 text-2xl font-bold tabular-nums text-white">
            {employeeSummaries.length}
          </div>
          <div className="text-[11px] tabular-nums text-sky-300">
            Сер. ККД: {(totals.avgEfficiency * 100).toFixed(1)}%
          </div>
        </div>
        <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Придатної продукції</span>
            <PackageCheck className="h-4 w-4 text-emerald-400" />
          </div>
          <div className="mt-2 text-2xl font-bold tabular-nums text-emerald-400">
            {totals.goodQty.toFixed(0)}
          </div>
        </div>
        <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Брак за зміну</span>
            <AlertOctagon className="h-4 w-4 text-rose-400" />
          </div>
          <div className="mt-2 text-2xl font-bold tabular-nums text-rose-400">
            {totals.defectQty.toFixed(0)}
          </div>
        </div>
        <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Виручка (продажі)</span>
            <DollarSign className="h-4 w-4 text-amber-400" />
          </div>
          <div className="mt-2 text-2xl font-bold tabular-nums text-amber-300">
            {salesSummary ? salesSummary.totalRevenue.toFixed(0) : "0"}
          </div>
          <div className="text-[11px] text-slate-500 tabular-nums">
            {salesSummary ? `${salesSummary.totalUnitsSold.toFixed(0)} шт. / ${salesSummary.soldPallets} пал.` : "0 шт."}
          </div>
        </div>
      </div>

      <section className="overflow-hidden rounded-2xl border border-slate-800 bg-slate-900 shadow-lg">
        <div className="border-b border-slate-800 px-5 py-4">
          <h2 className="text-lg font-semibold text-white">Рейтинг зміни (EarnedHours & KPI)</h2>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="bg-slate-950/60 text-xs uppercase tracking-wider text-slate-400">
              <tr>
                <th className="px-3 py-3 sm:px-5">Робітник</th>
                <th className="px-3 py-3 text-right">Заробл. год</th>
                <th className="hidden px-3 py-3 text-right lg:table-cell">Виробн. год</th>
                <th className="hidden px-3 py-3 text-right lg:table-cell">Доп. (підтв.)</th>
                <th className="hidden px-3 py-3 text-right lg:table-cell">Доп. (очікує)</th>
                <th className="px-3 py-3 text-right">Ефективн.</th>
                <th className="px-3 py-3 text-right">Якість</th>
                <th className="px-3 py-3 text-right sm:px-5">KPI коеф.</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-800">
              {sortedSummaries.map((item) => (
                <tr key={item.employeeId} className="hover:bg-slate-800/40">
                  <td className="px-3 py-3 sm:px-5">
                    <div className="font-semibold text-white">{item.employeeName}</div>
                    <div className="text-xs font-mono text-slate-400">{item.badgeCode}</div>
                  </td>
                  <td className="px-3 py-3 text-right font-semibold tabular-nums text-emerald-400">
                    {item.summary.earnedHours.toFixed(2)}
                  </td>
                  <td className="hidden px-3 py-3 text-right tabular-nums text-slate-300 lg:table-cell">
                    {item.summary.productionHours.toFixed(2)}
                  </td>
                  <td className="hidden px-3 py-3 text-right tabular-nums text-slate-300 lg:table-cell">
                    {(item.summary.approvedAuxiliaryHours * 60).toFixed(0)} хв
                  </td>
                  <td className="hidden px-3 py-3 text-right tabular-nums text-amber-300 lg:table-cell">
                    {(item.summary.pendingAuxiliaryHours * 60).toFixed(0)} хв
                  </td>
                  <td className="px-3 py-3 text-right tabular-nums text-slate-200">
                    {(item.summary.shiftEfficiency * 100).toFixed(1)}%
                  </td>
                  <td className="px-3 py-3 text-right tabular-nums text-sky-300">
                    {(item.summary.qualityFactor * 100).toFixed(1)}%
                  </td>
                  <td className="px-3 py-3 text-right sm:px-5">
                    <span
                      className={`inline-block rounded-lg border px-2.5 py-1 font-bold tabular-nums ${getMultiplierClass(item.summary.kpiMultiplier)}`}
                    >
                      {item.summary.kpiMultiplier.toFixed(2)}x
                    </span>
                  </td>
                </tr>
              ))}
              {sortedSummaries.length === 0 && (
                <tr>
                  <td colSpan={8} className="px-5 py-8 text-center text-sm text-slate-500">
                    У поточній зміні ще немає даних для відображення.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </section>

      <section className="overflow-hidden rounded-2xl border border-slate-800 bg-slate-900 shadow-lg">
        <div className="border-b border-slate-800 px-5 py-4">
          <h2 className="text-lg font-semibold text-white">Деталізація по операціях</h2>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="bg-slate-950/60 text-xs uppercase tracking-wider text-slate-400">
              <tr>
                <th className="px-5 py-3">Робітник</th>
                <th className="px-4 py-3">Операція</th>
                <th className="px-4 py-3 text-right">Придатно</th>
                <th className="px-4 py-3 text-right">Брак</th>
                <th className="px-4 py-3 text-right">Палети</th>
                <th className="px-4 py-3 text-right">KPI бал</th>
                <th className="px-5 py-3 text-right">Останній скан</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-800">
              {rows.map((row) => (
                <tr
                  key={`${row.employeeId}-${row.operationId}`}
                  className="hover:bg-slate-800/40"
                >
                  <td className="px-5 py-3">
                    <div className="font-medium text-white">{row.employeeName}</div>
                    <div className="text-xs font-mono text-slate-400">{row.badgeCode}</div>
                  </td>
                  <td className="px-4 py-3">
                    <div className="text-slate-200">{row.operationName}</div>
                    <div className="text-xs font-mono text-slate-500">{row.operationCode}</div>
                  </td>
                  <td className="px-4 py-3 text-right font-semibold tabular-nums text-emerald-400">
                    {row.goodQty.toFixed(0)}
                  </td>
                  <td className="px-4 py-3 text-right tabular-nums text-rose-400">
                    {row.defectQty.toFixed(0)}
                  </td>
                  <td className="px-4 py-3 text-right tabular-nums text-slate-300">
                    {row.palletsCount}
                  </td>
                  <td className="px-4 py-3 text-right font-semibold tabular-nums text-sky-300">
                    {row.kpiScore.toFixed(2)}
                  </td>
                  <td className="px-5 py-3 text-right font-mono text-xs tabular-nums text-slate-400">
                    {formatTime(row.lastScanAt)}
                  </td>
                </tr>
              ))}
              {rows.length === 0 && (
                <tr>
                  <td colSpan={7} className="px-5 py-8 text-center text-sm text-slate-500">
                    Ще немає жодного скану палети у цій зміні.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}
