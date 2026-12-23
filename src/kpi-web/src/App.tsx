import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { WifiOff } from "lucide-react";
import { kpiApi } from "./api/kpiApi";
import { TopNavBar } from "./components/TopNavBar";
import { useKpiHub } from "./hooks/useKpiHub";
import type {
  ActiveView,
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
import { ShopBoardView } from "./views/ShopBoardView";
import { SupervisorCabinetView } from "./views/SupervisorCabinetView";
import { WorkerTerminalView } from "./views/WorkerTerminalView";

export function App() {
  const [activeView, setActiveView] = useState<ActiveView>("worker");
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
  const refreshTimerRef = useRef<number | null>(null);

  const loadCatalogs = useCallback(async () => {
    try {
      const [operationsData, workstationTypesData, productsData, productRoutesData, tasksData] =
        await Promise.all([
          kpiApi.getOperations(),
          kpiApi.getWorkstationTypes(),
          kpiApi.getProducts(),
          kpiApi.getProductRoutes(),
          kpiApi.getAuxiliaryTasks()
        ]);

      setOperations(operationsData);
      setWorkstationTypes(workstationTypesData);
      setProducts(productsData);
      setProductRoutes(productRoutesData);
      setAuxiliaryTasks(tasksData);
      setApiError(null);
    } catch {
      setApiError("Не вдалося підключитися до API / PostgreSQL. Перевірте, чи запущено сервер.");
    }
  }, []);

  const loadLiveState = useCallback(async () => {
    try {
      const [healthData, boardData, palletsData, logsData] = await Promise.all([
        kpiApi.getHealth(),
        kpiApi.getBoard(),
        kpiApi.getPallets(),
        kpiApi.getAuxiliaryLogs()
      ]);

      setHealth(healthData);
      setBoard(boardData);
      setPallets(palletsData);
      setAuxiliaryLogs(logsData);
      setApiError(null);
      setRefreshKey((previous) => previous + 1);
    } catch {
      setApiError("Не вдалося підключитися до API / PostgreSQL. Перевірте, чи запущено сервер.");
    } finally {
      setIsLoading(false);
    }
  }, []);

  const loadAll = useCallback(async () => {
    await Promise.all([loadCatalogs(), loadLiveState()]);
  }, [loadCatalogs, loadLiveState]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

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

  const employeeSummaries = board?.employeeSummaries ?? [];

  return (
    <div className="min-h-screen bg-slate-950 text-slate-100">
      <TopNavBar
        activeView={activeView}
        onSelectView={setActiveView}
        activeShift={board?.activeShift ?? null}
        timeBoxPolicy={health?.timeBoxPolicy ?? null}
        connectionState={connectionState}
        pendingApprovalCount={pendingApprovalCount}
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
        ) : activeView === "worker" ? (
          <WorkerTerminalView
            operations={operations}
            workstationTypes={workstationTypes}
            pallets={pallets}
            auxiliaryTasks={auxiliaryTasks}
            auxiliaryLogs={auxiliaryLogs}
            employeeSummaries={employeeSummaries}
            onRefresh={loadLiveState}
          />
        ) : activeView === "board" ? (
          <ShopBoardView
            activeShift={board?.activeShift ?? null}
            rows={board?.rows ?? []}
            salesSummary={board?.salesSummary ?? null}
            employeeSummaries={employeeSummaries}
          />
        ) : (
          <SupervisorCabinetView
            operations={operations}
            workstationTypes={workstationTypes}
            productRoutes={productRoutes}
            pallets={pallets}
            products={products}
            auxiliaryTasks={auxiliaryTasks}
            auxiliaryLogs={auxiliaryLogs}
            refreshKey={refreshKey}
            onRefresh={loadAll}
          />
        )}
      </main>
    </div>
  );
}

export default App;
