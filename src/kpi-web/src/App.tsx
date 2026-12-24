import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { WifiOff } from "lucide-react";
import { kpiApi, setRolePin } from "./api/kpiApi";
import { RoleHeaderBar } from "./components/RoleHeaderBar";
import { useAppRoute } from "./hooks/useAppRoute";
import { useKpiHub } from "./hooks/useKpiHub";
import type {
  AuxiliaryTask,
  AuxiliaryWorkLog,
  HealthResponse,
  Operation,
  Pallet,
  Product,
  ProductRouteStep,
  ShiftBoardResponse,
  WorkstationType
} from "./types/kpi";
import { AdminView } from "./views/AdminView";
import { KioskTerminalView } from "./views/KioskTerminalView";
import { ShopBoardView } from "./views/ShopBoardView";
import { SupervisorView } from "./views/SupervisorView";

export function App() {
  const { route, navigate } = useAppRoute();
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [board, setBoard] = useState<ShiftBoardResponse | null>(null);
  const [operations, setOperations] = useState<Operation[]>([]);
  const [workstationTypes, setWorkstationTypes] = useState<WorkstationType[]>([]);
  const [productRoutes, setProductRoutes] = useState<ProductRouteStep[]>([]);
  const [pallets, setPallets] = useState<Pallet[]>([]);
  const [products, setProducts] = useState<Product[]>([]);
  const [auxiliaryTasks, setAuxiliaryTasks] = useState<AuxiliaryTask[]>([]);
  const [auxiliaryLogs, setAuxiliaryLogs] = useState<AuxiliaryWorkLog[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [apiError, setApiError] = useState<string | null>(null);
  const [refreshKey, setRefreshKey] = useState(0);
  const [supervisorUnlocked, setSupervisorUnlocked] = useState(false);
  const [adminUnlocked, setAdminUnlocked] = useState(false);
  const refreshTimerRef = useRef<number | null>(null);
  const routeRef = useRef(route);
  routeRef.current = route;

  const loadBaseCatalogs = useCallback(async () => {
    try {
      const [operationsData, workstationTypesData, tasksData] = await Promise.all([
        kpiApi.getOperations(),
        kpiApi.getWorkstationTypes(),
        kpiApi.getAuxiliaryTasks()
      ]);

      setOperations(operationsData);
      setWorkstationTypes(workstationTypesData);
      setAuxiliaryTasks(tasksData);
      setApiError(null);
    } catch {
      setApiError("Не вдалося підключитися до API / PostgreSQL. Перевірте, чи запущено сервер.");
    }
  }, []);

  const loadProductCatalogs = useCallback(async () => {
    try {
      const [productsData, productRoutesData] = await Promise.all([
        kpiApi.getProducts(),
        kpiApi.getProductRoutes()
      ]);
      setProducts(productsData);
      setProductRoutes(productRoutesData);
      setApiError(null);
    } catch {
      setApiError("Не вдалося підключитися до API / PostgreSQL. Перевірте, чи запущено сервер.");
    }
  }, []);

  const loadLiveState = useCallback(async () => {
    try {
      const needsPallets = routeRef.current === "supervisor";
      const [healthData, boardData, logsData, palletsData] = await Promise.all([
        kpiApi.getHealth(),
        kpiApi.getBoard(),
        kpiApi.getAuxiliaryLogs(),
        needsPallets ? kpiApi.getPallets() : Promise.resolve(null)
      ]);

      setHealth(healthData);
      setBoard(boardData);
      setAuxiliaryLogs(logsData);
      if (palletsData !== null) {
        setPallets(palletsData);
      }

      setApiError(null);
      setRefreshKey((previous) => previous + 1);
    } catch {
      setApiError("Не вдалося підключитися до API / PostgreSQL. Перевірте, чи запущено сервер.");
    } finally {
      setIsLoading(false);
    }
  }, []);

  const loadAll = useCallback(async () => {
    const tasks: Array<Promise<void>> = [loadBaseCatalogs(), loadLiveState()];
    if (routeRef.current === "supervisor" || routeRef.current === "admin") {
      tasks.push(loadProductCatalogs());
    }
    await Promise.all(tasks);
  }, [loadBaseCatalogs, loadLiveState, loadProductCatalogs]);

  useEffect(() => {
    void Promise.all([loadBaseCatalogs(), loadLiveState()]);
  }, [loadBaseCatalogs, loadLiveState]);

  useEffect(() => {
    if (route === "supervisor" || route === "admin") {
      void loadProductCatalogs();
    }
    if (route === "supervisor") {
      void kpiApi
        .getPallets()
        .then(setPallets)
        .catch(() => undefined);
    }
  }, [route, loadProductCatalogs]);

  useEffect(() => {
    return () => {
      if (refreshTimerRef.current !== null) {
        window.clearTimeout(refreshTimerRef.current);
      }
    };
  }, []);

  const scheduleLiveRefresh = useCallback(() => {
    if (refreshTimerRef.current !== null) {
      window.clearTimeout(refreshTimerRef.current);
    }
    refreshTimerRef.current = window.setTimeout(() => {
      refreshTimerRef.current = null;
      void loadLiveState();
    }, 150);
  }, [loadLiveState]);

  const connectionState = useKpiHub(scheduleLiveRefresh);

  const pendingApprovalCount = useMemo(
    () => auxiliaryLogs.filter((log) => log.status === "pending_approval").length,
    [auxiliaryLogs]
  );

  const handleSupervisorUnlocked = useCallback(() => setSupervisorUnlocked(true), []);
  const handleSupervisorLocked = useCallback(() => setSupervisorUnlocked(false), []);
  const handleAdminUnlocked = useCallback(() => setAdminUnlocked(true), []);
  const handleAdminLocked = useCallback(() => setAdminUnlocked(false), []);

  const employeeSummaries = board?.employeeSummaries ?? [];

  if (route === "kiosk") {
    return (
      <KioskTerminalView
        activeShift={board?.activeShift ?? null}
        connectionState={connectionState}
        operations={operations}
        workstationTypes={workstationTypes}
        auxiliaryTasks={auxiliaryTasks}
        auxiliaryLogs={auxiliaryLogs}
        employeeSummaries={employeeSummaries}
        refreshKey={refreshKey}
        onRefresh={loadLiveState}
        onNavigate={navigate}
      />
    );
  }

  const isCurrentRoleUnlocked =
    (route === "supervisor" && supervisorUnlocked) || (route === "admin" && adminUnlocked);

  const handleLockCurrentRole = () => {
    if (route === "supervisor") {
      setRolePin("supervisor", null);
      setSupervisorUnlocked(false);
    } else if (route === "admin") {
      setRolePin("admin", null);
      setAdminUnlocked(false);
    }
  };

  return (
    <div className="min-h-screen bg-slate-950 text-slate-100">
      <RoleHeaderBar
        route={route}
        onNavigate={navigate}
        activeShift={board?.activeShift ?? null}
        timeBoxPolicy={health?.timeBoxPolicy ?? null}
        connectionState={connectionState}
        pendingApprovalCount={pendingApprovalCount}
        isRoleUnlocked={isCurrentRoleUnlocked}
        onLockRole={handleLockCurrentRole}
      />

      <main className="mx-auto max-w-7xl px-4 py-6 sm:px-6">
        {apiError && (
          <div className="mb-6 flex items-center justify-between gap-4 rounded-2xl border border-rose-500/40 bg-rose-500/10 px-4 py-3 text-sm text-rose-200">
            <div className="flex items-center gap-2.5">
              <WifiOff className="h-5 w-5 shrink-0 text-rose-400" />
              <span>{apiError}</span>
            </div>
            <button
              type="button"
              onClick={() => void loadAll()}
              className="rounded-lg bg-rose-500/20 px-3 py-1.5 text-xs font-semibold text-rose-100 hover:bg-rose-500/30"
            >
              Повторити
            </button>
          </div>
        )}

        {isLoading ? (
          <div className="flex items-center justify-center rounded-2xl border border-slate-800 bg-slate-900 py-16 text-sm text-slate-400">
            Завантаження даних зміни...
          </div>
        ) : route === "tv" ? (
          <ShopBoardView
            activeShift={board?.activeShift ?? null}
            rows={board?.rows ?? []}
            salesSummary={board?.salesSummary ?? null}
            employeeSummaries={employeeSummaries}
          />
        ) : route === "supervisor" ? (
          <SupervisorView
            activeShift={board?.activeShift ?? null}
            pallets={pallets}
            products={products}
            workstationTypes={workstationTypes}
            auxiliaryTasks={auxiliaryTasks}
            auxiliaryLogs={auxiliaryLogs}
            refreshKey={refreshKey}
            isUnlocked={supervisorUnlocked}
            onUnlocked={handleSupervisorUnlocked}
            onLocked={handleSupervisorLocked}
            onRefresh={loadAll}
          />
        ) : (
          <AdminView
            operations={operations}
            workstationTypes={workstationTypes}
            products={products}
            productRoutes={productRoutes}
            refreshKey={refreshKey}
            isUnlocked={adminUnlocked}
            onUnlocked={handleAdminUnlocked}
            onLocked={handleAdminLocked}
            onRefresh={loadAll}
            onNavigate={navigate}
          />
        )}
      </main>
    </div>
  );
}

export default App;
