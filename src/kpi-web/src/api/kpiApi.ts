import type {
  AuxiliaryTask,
  AuxiliaryWorkLog,
  CreateEmployeePayload,
  CreateOperationPayload,
  CreatePalletPayload,
  CreateProductPayload,
  CreateScanPayload,
  CreateWorkstationTypePayload,
  Employee,
  EmployeeShiftAttendance,
  FactoryProfile,
  HealthResponse,
  Operation,
  Pallet,
  Product,
  ProductRouteStep,
  ProductWithRouteResponse,
  RecentScanEvent,
  ReverseScanResponse,
  ReworkQueueItem,
  ReworkResolutionResponse,
  RouteStepInput,
  ScanOutcome,
  Shift,
  ShiftAnalyticsResponse,
  ShiftBoardResponse,
  ShiftPayrollResponse,
  ShopDowntimeLog,
  StartDowntimePayload,
  TsplPrinterStatusResponse,
  TsplPrintResponse,
  UpdateEmployeeRolePayload,
  VerifyRoleResponse,
  WorkstationType
} from "../types/kpi";

export type AuthRole = "supervisor" | "admin";

const ROLE_PIN_KEYS: Record<AuthRole, string> = {
  supervisor: "kpi.supervisorPin",
  admin: "kpi.adminPin"
};

export function getRolePin(role: AuthRole): string {
  try {
    return window.sessionStorage.getItem(ROLE_PIN_KEYS[role]) ?? "";
  } catch {
    return "";
  }
}

export function setRolePin(role: AuthRole, pin: string | null): void {
  try {
    if (!pin) {
      window.sessionStorage.removeItem(ROLE_PIN_KEYS[role]);
    } else {
      window.sessionStorage.setItem(ROLE_PIN_KEYS[role], pin);
    }
  } catch {
    return;
  }
}

function authHeaders(role: AuthRole): Record<string, string> {
  if (role === "admin") {
    const adminPin = getRolePin("admin");
    return adminPin ? { "X-Admin-Pin": adminPin } : {};
  }

  const supervisorPin = getRolePin("supervisor");
  if (supervisorPin) {
    return { "X-Supervisor-Pin": supervisorPin };
  }

  const adminPin = getRolePin("admin");
  return adminPin ? { "X-Admin-Pin": adminPin } : {};
}

export class ApiRequestError extends Error {
  public readonly statusCode: number;
  public readonly errorCode: string | null;

  constructor(message: string, statusCode: number, errorCode: string | null = null) {
    super(message);
    this.name = "ApiRequestError";
    this.statusCode = statusCode;
    this.errorCode = errorCode;
  }
}

async function parseErrorMessage(response: Response): Promise<{ message: string; errorCode: string | null }> {
  const fallback = `Помилка запиту (${response.status})`;
  try {
    const payload = (await response.json()) as {
      error?: string;
      errorMessage?: string;
      errorCode?: string | null;
    };
    const message = payload.errorMessage ?? payload.error ?? fallback;
    return { message, errorCode: payload.errorCode ?? null };
  } catch {
    return { message: fallback, errorCode: null };
  }
}

async function requestJson<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, {
    ...init,
    headers: {
      "Content-Type": "application/json",
      ...init?.headers
    }
  });

  if (!response.ok) {
    const details = await parseErrorMessage(response);
    throw new ApiRequestError(details.message, response.status, details.errorCode);
  }

  return (await response.json()) as T;
}

export const kpiApi = {
  getHealth(): Promise<HealthResponse> {
    return requestJson<HealthResponse>("/api/health");
  },

  getBoard(): Promise<ShiftBoardResponse> {
    return requestJson<ShiftBoardResponse>("/api/board");
  },

  verifyRolePin(pin: string, requiredRole: AuthRole): Promise<VerifyRoleResponse> {
    return requestJson<VerifyRoleResponse>("/api/auth/verify", {
      method: "POST",
      body: JSON.stringify({ pin, requiredRole })
    });
  },

  getSupervisorEmployees(role: AuthRole = "supervisor"): Promise<Employee[]> {
    return requestJson<Employee[]>("/api/supervisor/employees", {
      headers: authHeaders(role)
    });
  },

  getShiftAnalytics(role: AuthRole = "supervisor"): Promise<ShiftAnalyticsResponse> {
    return requestJson<ShiftAnalyticsResponse>("/api/analytics/shift", {
      headers: authHeaders(role)
    });
  },

  getShiftPayroll(baseHourlyRate?: number): Promise<ShiftPayrollResponse> {
    const query =
      baseHourlyRate !== undefined && Number.isFinite(baseHourlyRate)
        ? `?baseHourlyRate=${encodeURIComponent(String(baseHourlyRate))}`
        : "";
    return requestJson<ShiftPayrollResponse>(`/api/payroll/shift${query}`, {
      headers: authHeaders("admin")
    });
  },

  createEmployee(payload: CreateEmployeePayload): Promise<Employee> {
    return requestJson<Employee>("/api/employees", {
      method: "POST",
      headers: authHeaders("admin"),
      body: JSON.stringify(payload)
    });
  },

  updateEmployeeRole(employeeId: number, payload: UpdateEmployeeRolePayload): Promise<Employee> {
    return requestJson<Employee>(`/api/employees/${employeeId}/role`, {
      method: "PATCH",
      headers: authHeaders("admin"),
      body: JSON.stringify(payload)
    });
  },

  regenerateEmployeeQr(employeeId: number): Promise<Employee> {
    return requestJson<Employee>(`/api/employees/${employeeId}/regenerate-qr`, {
      method: "POST",
      headers: authHeaders("admin")
    });
  },

  resolveEmployee(code: string): Promise<Employee> {
    return requestJson<Employee>(`/api/employees/resolve?code=${encodeURIComponent(code)}`);
  },

  getWorkstationTypes(): Promise<WorkstationType[]> {
    return requestJson<WorkstationType[]>("/api/workstation-types");
  },

  createWorkstationType(payload: CreateWorkstationTypePayload): Promise<WorkstationType> {
    return requestJson<WorkstationType>("/api/workstation-types", {
      method: "POST",
      headers: authHeaders("admin"),
      body: JSON.stringify(payload)
    });
  },

  getOperations(): Promise<Operation[]> {
    return requestJson<Operation[]>("/api/operations");
  },

  createOperation(payload: CreateOperationPayload): Promise<Operation> {
    return requestJson<Operation>("/api/operations", {
      method: "POST",
      headers: authHeaders("admin"),
      body: JSON.stringify(payload)
    });
  },

  getPallets(): Promise<Pallet[]> {
    return requestJson<Pallet[]>("/api/pallets");
  },

  createPallet(payload: CreatePalletPayload, role: AuthRole = "supervisor"): Promise<Pallet> {
    return requestJson<Pallet>("/api/pallets", {
      method: "POST",
      headers: authHeaders(role),
      body: JSON.stringify(payload)
    });
  },

  getProducts(): Promise<Product[]> {
    return requestJson<Product[]>("/api/products");
  },

  getProductRoutes(productId?: number): Promise<ProductRouteStep[]> {
    const query = productId !== undefined ? `?productId=${encodeURIComponent(String(productId))}` : "";
    return requestJson<ProductRouteStep[]>(`/api/products/routes${query}`);
  },

  createProduct(payload: CreateProductPayload): Promise<ProductWithRouteResponse> {
    return requestJson<ProductWithRouteResponse>("/api/products", {
      method: "POST",
      headers: authHeaders("admin"),
      body: JSON.stringify(payload)
    });
  },

  updateProductRoute(productId: number, routeSteps: RouteStepInput[]): Promise<ProductRouteStep[]> {
    return requestJson<ProductRouteStep[]>(`/api/products/${productId}/route`, {
      method: "PUT",
      headers: authHeaders("admin"),
      body: JSON.stringify({ routeSteps })
    });
  },

  updateProductPrice(sku: string, salePrice: number): Promise<Product> {
    return requestJson<Product>(`/api/products/${encodeURIComponent(sku)}/price`, {
      method: "PATCH",
      headers: authHeaders("admin"),
      body: JSON.stringify({ salePrice })
    });
  },

  async submitScan(payload: CreateScanPayload): Promise<ScanOutcome> {
    const response = await fetch("/api/scans", {
      method: "POST",
      headers: {
        "Content-Type": "application/json"
      },
      body: JSON.stringify(payload)
    });

    const body = (await response.json()) as ScanOutcome;
    if (!response.ok) {
      throw new ApiRequestError(
        body.errorMessage ?? `Скан відхилено (${response.status})`,
        response.status,
        body.errorCode
      );
    }

    return body;
  },

  getAuxiliaryTasks(): Promise<AuxiliaryTask[]> {
    return requestJson<AuxiliaryTask[]>("/api/auxiliary/tasks");
  },

  getAuxiliaryLogs(shiftId?: number, employeeId?: number): Promise<AuxiliaryWorkLog[]> {
    const params = new URLSearchParams();
    if (shiftId !== undefined) {
      params.set("shiftId", String(shiftId));
    }
    if (employeeId !== undefined) {
      params.set("employeeId", String(employeeId));
    }
    const suffix = params.toString();
    return requestJson<AuxiliaryWorkLog[]>(`/api/auxiliary/logs${suffix ? `?${suffix}` : ""}`);
  },

  startAuxiliary(badgeCode: string, taskCode: string): Promise<AuxiliaryWorkLog> {
    return requestJson<AuxiliaryWorkLog>("/api/auxiliary/start", {
      method: "POST",
      body: JSON.stringify({ badgeCode, taskCode })
    });
  },

  stopAuxiliary(badgeCode: string): Promise<AuxiliaryWorkLog> {
    return requestJson<AuxiliaryWorkLog>("/api/auxiliary/stop", {
      method: "POST",
      body: JSON.stringify({ badgeCode })
    });
  },

  recordMicroTask(badgeCode: string, taskCode: string): Promise<AuxiliaryWorkLog> {
    return requestJson<AuxiliaryWorkLog>("/api/auxiliary/micro-task", {
      method: "POST",
      body: JSON.stringify({ badgeCode, taskCode })
    });
  },

  approveAuxiliary(
    id: number,
    approvedBy: string,
    approve: boolean,
    role: AuthRole = "supervisor"
  ): Promise<AuxiliaryWorkLog> {
    return requestJson<AuxiliaryWorkLog>(`/api/auxiliary/${id}/approve`, {
      method: "POST",
      headers: authHeaders(role),
      body: JSON.stringify({ approvedBy, approve })
    });
  },

  switchToNextShift(role: AuthRole = "supervisor"): Promise<Shift> {
    return requestJson<Shift>("/api/shifts/next", {
      method: "POST",
      headers: authHeaders(role)
    });
  },

  getTsplPrinterStatus(): Promise<TsplPrinterStatusResponse> {
    return requestJson<TsplPrinterStatusResponse>("/api/printers/tspl/status");
  },

  printTsplViaServer(
    bluetoothMac: string,
    tsplContent: string,
    role: AuthRole = "supervisor"
  ): Promise<TsplPrintResponse> {
    return requestJson<TsplPrintResponse>("/api/printers/tspl/print", {
      method: "POST",
      headers: authHeaders(role),
      body: JSON.stringify({ bluetoothMac, tsplContent })
    });
  },

  getFactoryProfile(): Promise<FactoryProfile> {
    return requestJson<FactoryProfile>("/api/factory/profile");
  },

  getRecentScans(limit: number = 50, role: AuthRole = "supervisor"): Promise<RecentScanEvent[]> {
    return requestJson<RecentScanEvent[]>(`/api/scans/recent?limit=${encodeURIComponent(String(limit))}`, {
      headers: authHeaders(role)
    });
  },

  reverseScan(
    scanEventId: number,
    reasonCode: string,
    reversedBy: string,
    role: AuthRole = "supervisor"
  ): Promise<ReverseScanResponse> {
    return requestJson<ReverseScanResponse>(`/api/scans/${scanEventId}/reverse`, {
      method: "POST",
      headers: authHeaders(role),
      body: JSON.stringify({ reasonCode, reversedBy })
    });
  },

  getShiftAttendance(role: AuthRole = "supervisor"): Promise<EmployeeShiftAttendance[]> {
    return requestJson<EmployeeShiftAttendance[]>("/api/attendance/shift", {
      headers: authHeaders(role)
    });
  },

  checkInEmployee(badgeCode: string): Promise<EmployeeShiftAttendance> {
    return requestJson<EmployeeShiftAttendance>("/api/attendance/check-in", {
      method: "POST",
      body: JSON.stringify({ badgeCode })
    });
  },

  checkOutEmployee(badgeCode: string): Promise<EmployeeShiftAttendance> {
    return requestJson<EmployeeShiftAttendance>("/api/attendance/check-out", {
      method: "POST",
      body: JSON.stringify({ badgeCode })
    });
  },

  getActiveDowntime(): Promise<ShopDowntimeLog[]> {
    return requestJson<ShopDowntimeLog[]>("/api/downtime/active");
  },

  getShiftDowntimeLogs(role: AuthRole = "supervisor"): Promise<ShopDowntimeLog[]> {
    return requestJson<ShopDowntimeLog[]>("/api/downtime/shift", {
      headers: authHeaders(role)
    });
  },

  startDowntime(payload: StartDowntimePayload, role: AuthRole = "supervisor"): Promise<ShopDowntimeLog> {
    return requestJson<ShopDowntimeLog>("/api/downtime/start", {
      method: "POST",
      headers: authHeaders(role),
      body: JSON.stringify(payload)
    });
  },

  stopDowntime(downtimeId: number, endedBy: string, role: AuthRole = "supervisor"): Promise<ShopDowntimeLog> {
    return requestJson<ShopDowntimeLog>(`/api/downtime/${downtimeId}/stop`, {
      method: "POST",
      headers: authHeaders(role),
      body: JSON.stringify({ endedBy })
    });
  },

  getReworkQueue(status: string = "pending", role: AuthRole = "supervisor"): Promise<ReworkQueueItem[]> {
    return requestJson<ReworkQueueItem[]>(
      `/api/rework/queue?status=${encodeURIComponent(status)}`,
      {
        headers: authHeaders(role)
      }
    );
  },

  resolveReworkItem(
    reworkId: number,
    repaired: boolean,
    resolvedBy: string,
    role: AuthRole = "supervisor"
  ): Promise<ReworkResolutionResponse> {
    return requestJson<ReworkResolutionResponse>(`/api/rework/${reworkId}/resolve`, {
      method: "POST",
      headers: authHeaders(role),
      body: JSON.stringify({ repaired, resolvedBy })
    });
  }
};
