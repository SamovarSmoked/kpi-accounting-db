import type {
  AuxiliaryTask,
  AuxiliaryWorkLog,
  CreateEmployeePayload,
  CreateOperationPayload,
  CreatePalletPayload,
  CreateScanPayload,
  Employee,
  HealthResponse,
  Operation,
  Pallet,
  Product,
  ScanOutcome,
  Shift,
  ShiftBoardResponse,
  ShiftPayrollResponse,
  TsplPrinterStatusResponse,
  TsplPrintResponse
} from "../types/kpi";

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

  getShiftPayroll(baseHourlyRate?: number): Promise<ShiftPayrollResponse> {
    const query =
      baseHourlyRate !== undefined && Number.isFinite(baseHourlyRate)
        ? `?baseHourlyRate=${encodeURIComponent(String(baseHourlyRate))}`
        : "";
    return requestJson<ShiftPayrollResponse>(`/api/payroll/shift${query}`);
  },

  getEmployees(): Promise<Employee[]> {
    return requestJson<Employee[]>("/api/employees");
  },

  createEmployee(payload: CreateEmployeePayload): Promise<Employee> {
    return requestJson<Employee>("/api/employees", {
      method: "POST",
      body: JSON.stringify(payload)
    });
  },

  regenerateEmployeeQr(employeeId: number): Promise<Employee> {
    return requestJson<Employee>(`/api/employees/${employeeId}/regenerate-qr`, {
      method: "POST"
    });
  },

  resolveEmployee(code: string): Promise<Employee> {
    return requestJson<Employee>(`/api/employees/resolve?code=${encodeURIComponent(code)}`);
  },

  getOperations(): Promise<Operation[]> {
    return requestJson<Operation[]>("/api/operations");
  },

  createOperation(payload: CreateOperationPayload): Promise<Operation> {
    return requestJson<Operation>("/api/operations", {
      method: "POST",
      body: JSON.stringify(payload)
    });
  },

  getPallets(): Promise<Pallet[]> {
    return requestJson<Pallet[]>("/api/pallets");
  },

  createPallet(payload: CreatePalletPayload): Promise<Pallet> {
    return requestJson<Pallet>("/api/pallets", {
      method: "POST",
      body: JSON.stringify(payload)
    });
  },

  getProducts(): Promise<Product[]> {
    return requestJson<Product[]>("/api/products");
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
      body: JSON.stringify({ approvedBy, approve })
    });
  },

  switchToNextShift(): Promise<Shift> {
    return requestJson<Shift>("/api/shifts/next", {
      method: "POST"
    });
  },

  getTsplPrinterStatus(): Promise<TsplPrinterStatusResponse> {
    return requestJson<TsplPrinterStatusResponse>("/api/printers/tspl/status");
  },

  printTsplViaServer(bluetoothMac: string, tsplContent: string): Promise<TsplPrintResponse> {
    return requestJson<TsplPrintResponse>("/api/printers/tspl/print", {
      method: "POST",
      body: JSON.stringify({ bluetoothMac, tsplContent })
    });
  }
};
