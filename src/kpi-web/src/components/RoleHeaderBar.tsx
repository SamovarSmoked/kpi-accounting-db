import { Factory, Lock, Monitor, ScanLine, ShieldCheck, SlidersHorizontal } from "lucide-react";
import type { AppRoute, HubConnectionState, Shift } from "../types/kpi";

interface RoleHeaderBarProps {
  route: AppRoute;
  onNavigate: (route: AppRoute) => void;
  activeShift: Shift | null;
  timeBoxPolicy: string | null;
  connectionState: HubConnectionState;
  pendingApprovalCount: number;
  isRoleUnlocked?: boolean;
  onLockRole?: () => void;
}

const CONNECTION_LABELS: Record<HubConnectionState, string> = {
  connected: "Live",
  reconnecting: "Перепідключення",
  disconnected: "Офлайн"
};

const CONNECTION_DOT_STYLES: Record<HubConnectionState, string> = {
  connected: "bg-emerald-400 shadow-[0_0_8px_rgba(52,211,153,0.8)]",
  reconnecting: "bg-amber-400 animate-pulse",
  disconnected: "bg-rose-500"
};

const ROLE_LABELS: Record<Exclude<AppRoute, "kiosk">, { label: string; badgeClass: string }> = {
  supervisor: {
    label: "Кабінет майстра",
    badgeClass: "border-sky-500/40 bg-sky-500/15 text-sky-300"
  },
  admin: {
    label: "Панель адміністратора",
    badgeClass: "border-violet-500/40 bg-violet-500/15 text-violet-300"
  },
  tv: {
    label: "TV-табло цеху",
    badgeClass: "border-emerald-500/40 bg-emerald-500/15 text-emerald-300"
  }
};

export function RoleHeaderBar({
  route,
  onNavigate,
  activeShift,
  timeBoxPolicy,
  connectionState,
  pendingApprovalCount,
  isRoleUnlocked = false,
  onLockRole
}: RoleHeaderBarProps) {
  const navItems: Array<{ id: AppRoute; label: string; icon: typeof ScanLine; badge?: number }> = [
    { id: "kiosk", label: "Кіоск", icon: ScanLine },
    { id: "tv", label: "TV-табло", icon: Monitor },
    {
      id: "supervisor",
      label: "Майстер",
      icon: ShieldCheck,
      badge: pendingApprovalCount > 0 ? pendingApprovalCount : undefined
    },
    { id: "admin", label: "Адмін", icon: SlidersHorizontal }
  ];

  const roleMeta = route !== "kiosk" ? ROLE_LABELS[route] : null;

  return (
    <header className="no-print sticky top-0 z-30 border-b border-slate-800 bg-slate-900/95 backdrop-blur">
      <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-3 px-4 py-3 sm:px-6">
        <div className="flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-emerald-500/15 text-emerald-400 ring-1 ring-emerald-500/30">
            <Factory className="h-5 w-5" />
          </div>
          <div>
            <div className="flex items-center gap-2">
              <span className="text-base font-semibold tracking-tight text-white">KPI System</span>
              {roleMeta && (
                <span className={`rounded-md border px-2 py-0.5 text-[11px] font-medium ${roleMeta.badgeClass}`}>
                  {roleMeta.label}
                </span>
              )}
            </div>
            <div className="text-xs text-slate-400">Виробничий облік у реальному часі</div>
          </div>
        </div>

        <nav className="flex flex-wrap items-center gap-1 rounded-xl border border-slate-800 bg-slate-950/70 p-1">
          {navItems.map((item) => {
            const Icon = item.icon;
            const isActive = route === item.id;
            return (
              <button
                key={item.id}
                type="button"
                onClick={() => onNavigate(item.id)}
                className={`flex items-center gap-1.5 rounded-lg px-3 py-2 text-sm font-medium transition ${
                  isActive
                    ? "bg-emerald-500 text-slate-950 shadow-sm"
                    : "text-slate-300 hover:bg-slate-800 hover:text-white"
                }`}
              >
                <Icon className="h-4 w-4" />
                <span>{item.label}</span>
                {item.badge !== undefined && (
                  <span
                    className={`rounded-full px-1.5 py-0.5 text-[11px] font-bold leading-none tabular-nums ${
                      isActive ? "bg-slate-950 text-amber-300" : "bg-amber-500/20 text-amber-300"
                    }`}
                  >
                    {item.badge}
                  </span>
                )}
              </button>
            );
          })}
        </nav>

        <div className="flex flex-wrap items-center gap-2 text-xs">
          {activeShift && (
            <span className="rounded-lg border border-slate-700 bg-slate-800/80 px-2.5 py-1.5 font-medium text-slate-200">
              {activeShift.name}
            </span>
          )}
          {timeBoxPolicy && route === "admin" && (
            <span className="rounded-lg border border-sky-500/30 bg-sky-500/10 px-2.5 py-1.5 font-medium text-sky-300">
              Time-Box: {timeBoxPolicy}
            </span>
          )}
          <span className="flex items-center gap-1.5 rounded-lg border border-slate-700 bg-slate-800/80 px-2.5 py-1.5 font-medium text-slate-200">
            <span className={`h-2 w-2 rounded-full ${CONNECTION_DOT_STYLES[connectionState]}`} />
            {CONNECTION_LABELS[connectionState]}
          </span>
          {isRoleUnlocked && onLockRole && (
            <button
              type="button"
              onClick={onLockRole}
              className="flex items-center gap-1 rounded-lg border border-slate-700 bg-slate-800 px-2.5 py-1.5 font-medium text-slate-200 hover:bg-slate-700"
            >
              <Lock className="h-3.5 w-3.5" />
              Заблокувати
            </button>
          )}
        </div>
      </div>
    </header>
  );
}
