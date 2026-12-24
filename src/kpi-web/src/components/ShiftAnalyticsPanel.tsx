import { useMemo } from "react";
import {
  Activity,
  Award,
  BarChart3,
  Clock,
  DollarSign,
  Package,
  ShieldCheck
} from "lucide-react";
import type { ShiftAnalyticsResponse } from "../types/kpi";

interface ShiftAnalyticsPanelProps {
  analytics: ShiftAnalyticsResponse | null;
  isLoading: boolean;
  showRevenue?: boolean;
}

function formatHourLabel(isoString: string): string {
  const date = new Date(isoString);
  return date.toLocaleTimeString("uk-UA", {
    hour: "2-digit",
    minute: "2-digit"
  });
}

function getEfficiencyBarClass(efficiency: number): string {
  if (efficiency >= 1.05) {
    return "bg-emerald-500";
  }
  if (efficiency >= 0.85) {
    return "bg-sky-500";
  }
  return "bg-amber-500";
}

export function ShiftAnalyticsPanel({
  analytics,
  isLoading,
  showRevenue = true
}: ShiftAnalyticsPanelProps) {
  const derived = useMemo(() => {
    if (!analytics) {
      return null;
    }

    let maxHourlyTotal = 1;
    for (const bucket of analytics.hourlyBuckets) {
      const value = bucket.goodQty + bucket.defectQty;
      if (value > maxHourlyTotal) {
        maxHourlyTotal = value;
      }
    }

    const totalPallets =
      analytics.palletStatuses.inProduction +
      analytics.palletStatuses.packed +
      analytics.palletStatuses.sold +
      analytics.palletStatuses.scrapped;

    let maxOpTotal = 1;
    for (const op of analytics.operationBreakdown) {
      const value = op.goodQty + op.defectQty;
      if (value > maxOpTotal) {
        maxOpTotal = value;
      }
    }

    const sortedWorkers = [...analytics.employeePerformance].sort(
      (left, right) => right.summary.shiftEfficiency - left.summary.shiftEfficiency
    );
    let maxEfficiency = 1.2;
    for (const item of sortedWorkers) {
      if (item.summary.shiftEfficiency > maxEfficiency) {
        maxEfficiency = item.summary.shiftEfficiency;
      }
    }

    const shiftProgressPct = Math.min(
      100,
      Math.round((analytics.elapsedShiftHours / Math.max(1, analytics.standardShiftHours)) * 100)
    );

    const funnelItems = [
      {
        label: "В роботі",
        count: analytics.palletStatuses.inProduction,
        barClass: "bg-sky-500",
        textClass: "text-sky-300"
      },
      {
        label: "Упаковано",
        count: analytics.palletStatuses.packed,
        barClass: "bg-indigo-500",
        textClass: "text-indigo-300"
      },
      {
        label: "Відвантажено",
        count: analytics.palletStatuses.sold,
        barClass: "bg-emerald-500",
        textClass: "text-emerald-300"
      },
      {
        label: "Списано (брак)",
        count: analytics.palletStatuses.scrapped,
        barClass: "bg-rose-500",
        textClass: "text-rose-300"
      }
    ];

    return {
      maxHourlyTotal,
      totalPallets,
      maxOpTotal,
      sortedWorkers,
      maxEfficiency,
      shiftProgressPct,
      funnelItems
    };
  }, [analytics]);

  if (isLoading && !analytics) {
    return (
      <div className="rounded-2xl border border-slate-800 bg-slate-900 p-10 text-center text-sm text-slate-400">
        Завантаження аналітики зміни...
      </div>
    );
  }

  if (!analytics || !derived) {
    return (
      <div className="rounded-2xl border border-slate-800 bg-slate-900 p-10 text-center text-sm text-slate-400">
        Дані аналітики поки недоступні.
      </div>
    );
  }

  const {
    maxHourlyTotal,
    totalPallets,
    maxOpTotal,
    sortedWorkers,
    maxEfficiency,
    shiftProgressPct,
    funnelItems
  } = derived;

  return (
    <div className="space-y-6">
      <div className={`grid gap-4 sm:grid-cols-2 ${showRevenue ? "lg:grid-cols-5" : "lg:grid-cols-4"}`}>
        <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Середній ККД зміни</span>
            <Activity className="h-4 w-4 text-emerald-400" />
          </div>
          <div className="mt-2 text-2xl font-bold tabular-nums text-emerald-400">
            {(analytics.overallEfficiency * 100).toFixed(1)}%
          </div>
          <div className="mt-1 text-[11px] text-slate-500">
            Активних робітників: {analytics.activeWorkersCount}
          </div>
        </div>

        <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Якість випуску</span>
            <ShieldCheck className="h-4 w-4 text-sky-400" />
          </div>
          <div className="mt-2 text-2xl font-bold tabular-nums text-sky-300">
            {(analytics.overallQualityFactor * 100).toFixed(1)}%
          </div>
          <div className="mt-1 text-[11px] tabular-nums text-slate-400">
            {analytics.totalGoodQty.toFixed(0)} придат. /{" "}
            <span className="text-rose-400">{analytics.totalDefectQty.toFixed(0)} брак</span>
          </div>
        </div>

        <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Час зміни</span>
            <Clock className="h-4 w-4 text-indigo-400" />
          </div>
          <div className="mt-2 text-2xl font-bold tabular-nums text-white">
            {analytics.elapsedShiftHours.toFixed(1)} / {analytics.standardShiftHours.toFixed(0)} год
          </div>
          <div className="mt-2 h-1.5 overflow-hidden rounded-full bg-slate-800">
            <div
              className="h-full rounded-full bg-indigo-500 transition-all"
              style={{ width: `${shiftProgressPct}%` }}
            />
          </div>
        </div>

        <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Зароблено нормо-год</span>
            <Award className="h-4 w-4 text-amber-400" />
          </div>
          <div className="mt-2 text-2xl font-bold tabular-nums text-amber-300">
            {analytics.totalEarnedHours.toFixed(2)}
          </div>
          <div className="mt-1 text-[11px] text-slate-500">Сума EarnedHours зміни</div>
        </div>

        {showRevenue && (
          <div className="rounded-2xl border border-slate-800 bg-slate-900 p-4">
            <div className="flex items-center justify-between text-xs text-slate-400">
              <span>Виручка / Прибуток</span>
              <DollarSign className="h-4 w-4 text-emerald-400" />
            </div>
            <div className="mt-2 text-2xl font-bold tabular-nums text-white">
              {analytics.salesSummary.totalRevenue.toFixed(0)}
            </div>
            <div className="mt-1 text-[11px] tabular-nums text-emerald-400">
              Прибуток: {analytics.salesSummary.totalProfit.toFixed(0)} ({analytics.salesSummary.soldPallets} пал.)
            </div>
          </div>
        )}
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
          <div className="mb-4 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <BarChart3 className="h-4 w-4 text-emerald-400" />
              <h3 className="text-sm font-semibold text-white">Погодинний виробіток зміни</h3>
            </div>
            <div className="flex items-center gap-3 text-[11px] text-slate-400">
              <span className="flex items-center gap-1">
                <span className="h-2.5 w-2.5 rounded-sm bg-emerald-500" />
                Придатно
              </span>
              <span className="flex items-center gap-1">
                <span className="h-2.5 w-2.5 rounded-sm bg-rose-500" />
                Брак
              </span>
            </div>
          </div>

          {analytics.hourlyBuckets.length === 0 ? (
            <div className="flex h-52 items-center justify-center rounded-xl border border-dashed border-slate-800 bg-slate-950/50 text-sm text-slate-500">
              У цій зміні ще немає погодинних сканів.
            </div>
          ) : (
            <div className="w-full overflow-x-auto">
              <svg viewBox="0 0 560 220" className="h-52 w-full min-w-[320px]">
                {[0, 0.25, 0.5, 0.75, 1].map((ratio) => {
                  const y = 180 - ratio * 150;
                  return (
                    <g key={ratio}>
                      <line x1="36" y1={y} x2="544" y2={y} stroke="#1e293b" strokeWidth="1" />
                      <text
                        x="30"
                        y={y + 4}
                        textAnchor="end"
                        fill="#64748b"
                        fontSize="10"
                      >
                        {Math.round(maxHourlyTotal * ratio)}
                      </text>
                    </g>
                  );
                })}
                {analytics.hourlyBuckets.map((bucket, index) => {
                  const count = analytics.hourlyBuckets.length;
                  const slotWidth = 500 / Math.max(count, 1);
                  const barWidth = Math.min(48, Math.max(14, slotWidth * 0.6));
                  const x = 40 + index * slotWidth + (slotWidth - barWidth) / 2;
                  const goodHeight = (bucket.goodQty / maxHourlyTotal) * 150;
                  const defectHeight = (bucket.defectQty / maxHourlyTotal) * 150;
                  const goodY = 180 - goodHeight;
                  const defectY = goodY - defectHeight;
                  return (
                    <g key={bucket.hourStart}>
                      <rect
                        x={x}
                        y={goodY}
                        width={barWidth}
                        height={Math.max(goodHeight, 0)}
                        rx="4"
                        fill="#10b981"
                      />
                      {defectHeight > 0 && (
                        <rect
                          x={x}
                          y={defectY}
                          width={barWidth}
                          height={defectHeight}
                          rx="3"
                          fill="#f43f5e"
                        />
                      )}
                      <text
                        x={x + barWidth / 2}
                        y={Math.max(16, defectY - 6)}
                        textAnchor="middle"
                        fill="#e2e8f0"
                        fontSize="10"
                        fontWeight="600"
                      >
                        {(bucket.goodQty + bucket.defectQty).toFixed(0)}
                      </text>
                      <text
                        x={x + barWidth / 2}
                        y="200"
                        textAnchor="middle"
                        fill="#94a3b8"
                        fontSize="10"
                      >
                        {formatHourLabel(bucket.hourStart)}
                      </text>
                    </g>
                  );
                })}
              </svg>
            </div>
          )}
        </section>

        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
          <div className="mb-4 flex items-center gap-2">
            <Activity className="h-4 w-4 text-sky-400" />
            <h3 className="text-sm font-semibold text-white">ККД працівників у зміні</h3>
          </div>

          {sortedWorkers.length === 0 ? (
            <div className="flex h-52 items-center justify-center rounded-xl border border-dashed border-slate-800 bg-slate-950/50 text-sm text-slate-500">
              Ще немає активних працівників за цю зміну.
            </div>
          ) : (
            <div className="max-h-52 space-y-3 overflow-y-auto pr-1">
              {sortedWorkers.map((item) => {
                const effPct = item.summary.shiftEfficiency * 100;
                const widthPct = Math.min(100, (item.summary.shiftEfficiency / maxEfficiency) * 100);
                return (
                  <div key={item.employeeId} className="space-y-1">
                    <div className="flex items-center justify-between text-xs">
                      <span className="truncate font-medium text-slate-200">
                        {item.employeeName}{" "}
                        <span className="font-mono text-slate-500">({item.badgeCode})</span>
                      </span>
                      <span className="shrink-0 font-semibold tabular-nums text-white">
                        {effPct.toFixed(1)}% · {item.summary.kpiMultiplier.toFixed(2)}x
                      </span>
                    </div>
                    <div className="relative h-2.5 overflow-hidden rounded-full bg-slate-800">
                      <div
                        className={`h-full rounded-full transition-all ${getEfficiencyBarClass(item.summary.shiftEfficiency)}`}
                        style={{ width: `${Math.max(4, widthPct)}%` }}
                      />
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </section>
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
          <div className="mb-4 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Package className="h-4 w-4 text-indigo-400" />
              <h3 className="text-sm font-semibold text-white">Воронка станів палет</h3>
            </div>
            <span className="text-xs tabular-nums text-slate-400">Всього: {totalPallets}</span>
          </div>

          <div className="mb-4 flex h-4 overflow-hidden rounded-full bg-slate-800">
            {totalPallets > 0 &&
              funnelItems.map((item) => {
                const widthPct = (item.count / totalPallets) * 100;
                if (widthPct <= 0) {
                  return null;
                }
                return (
                  <div
                    key={item.label}
                    className={item.barClass}
                    style={{ width: `${widthPct}%` }}
                    title={`${item.label}: ${item.count}`}
                  />
                );
              })}
          </div>

          <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
            {funnelItems.map((item) => (
              <div key={item.label} className="rounded-xl border border-slate-800 bg-slate-950 p-3">
                <div className="text-[11px] text-slate-400">{item.label}</div>
                <div className={`mt-1 text-xl font-bold tabular-nums ${item.textClass}`}>
                  {item.count}
                </div>
              </div>
            ))}
          </div>
        </section>

        <section className="rounded-2xl border border-slate-800 bg-slate-900 p-5">
          <h3 className="mb-4 text-sm font-semibold text-white">Пропускна здатність по операціях</h3>
          <div className="space-y-3">
            {analytics.operationBreakdown.map((op) => {
              const total = op.goodQty + op.defectQty;
              const goodWidth = (op.goodQty / maxOpTotal) * 100;
              const defectWidth = (op.defectQty / maxOpTotal) * 100;
              return (
                <div key={op.operationId} className="space-y-1">
                  <div className="flex items-center justify-between text-xs">
                    <span className="truncate font-medium text-slate-200">{op.operationName}</span>
                    <span className="shrink-0 tabular-nums text-slate-400">
                      <span className="font-semibold text-emerald-300">{op.goodQty.toFixed(0)}</span>
                      {op.defectQty > 0 && (
                        <span className="text-rose-400"> / {op.defectQty.toFixed(0)} брак</span>
                      )}{" "}
                      · {op.palletsCount} пал.
                    </span>
                  </div>
                  <div className="flex h-2.5 overflow-hidden rounded-full bg-slate-800">
                    {total > 0 && (
                      <>
                        <div className="bg-emerald-500" style={{ width: `${goodWidth}%` }} />
                        <div className="bg-rose-500" style={{ width: `${defectWidth}%` }} />
                      </>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        </section>
      </div>
    </div>
  );
}
