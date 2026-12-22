import { useCallback, useEffect, useMemo, useState } from "react";
import { WifiOff } from "lucide-react";
import { kpiApi } from "./api/kpiApi";
import { TopNavBar } from "./components/TopNavBar";
import { useKpiHub } from "./hooks/useKpiHub";
import type {
  ActiveView,
  AuxiliaryTask,
  AuxiliaryWorkLog,
  Employee,
  HealthResponse,
  Operation,
  Pallet,
  Product,
  ShiftBoardResponse
} from "./types/kpi";
import { ShopBoardView } from "./views/ShopBoardView";
import { SupervisorCabinetView } from "./views/SupervisorCabinetView";
import { WorkerTerminalView } from "./views/WorkerTerminalView";

export function App() {
  const [activeView, setActiveView] = useState<ActiveView>("worker");
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [board, setBoard] = useState<ShiftBoardResponse | null>(null);
  const [employees, setEmployees] = useState<Employee[]>([]);
  const [operations, setOperations] = useState<Operation[]>([]);
  const [pallets, setPallets] = useState<Pallet[]>([]);
  const [products, setProducts] = useState<Product[]>([]);
  const [auxiliaryTasks, setAuxiliaryTasks] = useState<AuxiliaryTask[]>([]);
  const [auxiliaryLogs, setAuxiliaryLogs] = useState<AuxiliaryWorkLog[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [apiError, setApiError] = useState<string | null>(null);
  const [refreshKey, setRefreshKey] = useState(0);

  const loadAll = useCallback(async () => {
    try {
      const [
        healthData,
        boardData,
        employeesData,
        operationsData,
        palletsData,
        productsData,
        tasksData,
        logsData
      ] = await Promise.all([
        kpiApi.getHealth(),
        kpiApi.getBoard(),
        kpiApi.getEmployees(),
        kpiApi.getOperations(),
        kpiApi.getPallets(),
        kpiApi.getProducts(),
        kpiApi.getAuxiliaryTasks(),
        kpiApi.getAuxiliaryLogs()
      ]);

      setHealth(healthData);
      setBoard(boardData);
      setEmployees(employeesData);
      setOperations(operationsData);
      setPallets(palletsData);
      setProducts(productsData);
      setAuxiliaryTasks(tasksData);
      setAuxiliaryLogs(logsData);
      setApiError(null);
      setRefreshKey((previous) => previous + 1);
    } catch {
      setApiError("Не вдалося підключитися до API / PostgreSQL. Перевірте, чи запущено сервер.");
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  const connectionState = useKpiHub(() => {
    void loadAll();
  });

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
            employees={employees}
            operations={operations}
            pallets={pallets}
            auxiliaryTasks={auxiliaryTasks}
            auxiliaryLogs={auxiliaryLogs}
            employeeSummaries={employeeSummaries}
            onRefresh={loadAll}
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
            employees={employees}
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
