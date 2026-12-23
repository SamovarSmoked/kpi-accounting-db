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
  HealthResponse,
  Operation,
  Pallet,
  Product,
  ProductRouteStep,
  ProductWithRouteResponse,
  RouteStepInput,
  ScanOutcome,
  Shift,
  ShiftBoardResponse,
  ShiftPayrollResponse,
  TsplPrinterStatusResponse,
  TsplPrintResponse,
  WorkstationType
} from "../types/kpi";

const SUPERVISOR_PIN_STORAGE_KEY = "kpi.supervisorPin";

export function getSupervisorPin(): string {
  try {
    return window.sessionStorage.getItem(SUPERVISOR_PIN_STORAGE_KEY) ?? "";
  } catch {
    return "";
  }
}

export function setSupervisorPin(pin: string | null): void {
  try {
    if (!pin) {
      window.sessionStorage.removeItem(SUPERVISOR_PIN_STORAGE_KEY);
    } else {
      window.sessionStorage.setItem(SUPERVISOR_PIN_STORAGE_KEY, pin);
    }
  } catch {
    return;
  }
}

function supervisorHeaders(): Record<string, string> {
  const pin = getSupervisorPin();
  return pin ? { "X-Supervisor-Pin": pin } : {};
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

  verifySupervisorPin(pin: string): Promise<{ authorized: boolean }> {
    return requestJson<{ authorized: boolean }>("/api/supervisor/verify", {
      method: "POST",
      body: JSON.stringify({ pin })
    });
  },

  getSupervisorEmployees(): Promise<Employee[]> {
    return requestJson<Employee[]>("/api/supervisor/employees", {
      headers: supervisorHeaders()
    });
  },

  getShiftPayroll(baseHourlyRate?: number): Promise<ShiftPayrollResponse> {
    const query =
      baseHourlyRate !== undefined && Number.isFinite(baseHourlyRate)
        ? `?baseHourlyRate=${encodeURIComponent(String(baseHourlyRate))}`
        : "";
    return requestJson<ShiftPayrollResponse>(`/api/payroll/shift${query}`, {
      headers: supervisorHeaders()
    });
  },

  getEmployees(): Promise<Employee[]> {
    return requestJson<Employee[]>("/api/employees");
  },

  createEmployee(payload: CreateEmployeePayload): Promise<Employee> {
    return requestJson<Employee>("/api/employees", {
      method: "POST",
      headers: supervisorHeaders(),
      body: JSON.stringify(payload)
    });
  },

  regenerateEmployeeQr(employeeId: number): Promise<Employee> {
    return requestJson<Employee>(`/api/employees/${employeeId}/regenerate-qr`, {
      method: "POST",
      headers: supervisorHeaders()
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
      headers: supervisorHeaders(),
      body: JSON.stringify(payload)
    });
  },

  getOperations(): Promise<Operation[]> {
    return requestJson<Operation[]>("/api/operations");
  },

  createOperation(payload: CreateOperationPayload): Promise<Operation> {
    return requestJson<Operation>("/api/operations", {
      method: "POST",
      headers: supervisorHeaders(),
      body: JSON.stringify(payload)
    });
  },

  getPallets(): Promise<Pallet[]> {
    return requestJson<Pallet[]>("/api/pallets");
  },

  createPallet(payload: CreatePalletPayload): Promise<Pallet> {
    return requestJson<Pallet>("/api/pallets", {
      method: "POST",
      headers: supervisorHeaders(),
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
      headers: supervisorHeaders(),
      body: JSON.stringify(payload)
    });
  },

  updateProductRoute(productId: number, routeSteps: RouteStepInput[]): Promise<ProductRouteStep[]> {
    return requestJson<ProductRouteStep[]>(`/api/products/${productId}/route`, {
      method: "PUT",
      headers: supervisorHeaders(),
      body: JSON.stringify({ routeSteps })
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

  approveAuxiliary(id: number, approvedBy: string, approve: boolean): Promise<AuxiliaryWorkLog> {
    return requestJson<AuxiliaryWorkLog>(`/api/auxiliary/${id}/approve`, {
      method: "POST",
      headers: supervisorHeaders(),
      body: JSON.stringify({ approvedBy, approve })
    });
  },

  switchToNextShift(): Promise<Shift> {
    return requestJson<Shift>("/api/shifts/next", {
      method: "POST",
      headers: supervisorHeaders()
    });
  },

  getTsplPrinterStatus(): Promise<TsplPrinterStatusResponse> {
    return requestJson<TsplPrinterStatusResponse>("/api/printers/tspl/status");
  },

  printTsplViaServer(bluetoothMac: string, tsplContent: string): Promise<TsplPrintResponse> {
    return requestJson<TsplPrintResponse>("/api/printers/tspl/print", {
      method: "POST",
      headers: supervisorHeaders(),
      body: JSON.stringify({ bluetoothMac, tsplContent })
    });
  }
};
