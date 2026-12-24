export type AppRoute = "kiosk" | "supervisor" | "admin" | "tv";

export type SystemRole = "worker" | "supervisor" | "admin" | "director";

export type HubConnectionState = "connected" | "reconnecting" | "disconnected";

export interface HealthResponse {
  status: string;
  activeShiftId: number;
  timeBoxPolicy: string;
}

export interface Shift {
  id: number;
  shiftOrder: number;
  name: string;
  startedAt: string;
  endedAt: string | null;
  isActive: boolean;
}

export interface Employee {
  id: number;
  fullName: string;
  badgeCode: string;
  qrToken?: string;
  defaultShiftId: number | null;
  roleTitle: string;
  isActive: boolean;
  systemRole: SystemRole;
}

export interface WorkstationType {
  id: number;
  code: string;
  name: string;
  isActive: boolean;
}

export interface ProductRouteStep {
  id: number;
  productId: number;
  operationId: number;
  stepOrder: number;
  operationCode: string;
  operationName: string;
  workstationTypeId?: number | null;
  workstationTypeCode?: string | null;
  workstationTypeName?: string | null;
}

export interface RouteStepInput {
  operationId: number;
  stepOrder: number;
}

export interface Operation {
  id: number;
  code: string;
  name: string;
  sequenceOrder: number;
  normPerHour: number;
  kpiWeight: number;
  isPacking: boolean;
  isFinalSale: boolean;
  version: number;
  isActive: boolean;
  minSecondsBetweenScans?: number | null;
  workstationTypeId?: number | null;
  workstationTypeCode?: string | null;
  workstationTypeName?: string | null;
}

export interface Product {
  id: number;
  sku: string;
  name: string;
  unitCost: number;
  salePrice: number;
}

export interface Pallet {
  id: number;
  qrCode: string;
  productId: number;
  plannedQty: number;
  status: string;
  lastCompletedOrder?: number;
  availableQty?: number;
}

export interface OperationStats {
  goodQty: number;
  defectQty: number;
  palletsCount: number;
  lastScanAt: string;
}

export interface KpiResult {
  executionRate: number;
  qualityFactor: number;
  score: number;
}

export interface SaleEntry {
  id: number;
  scanEventId: number;
  palletId: number;
  productId: number;
  shiftId: number;
  soldQty: number;
  unitCost: number;
  unitPrice: number;
  revenue: number;
  profit: number;
  soldAt: string;
}

export interface SalesSummary {
  soldPallets: number;
  totalUnitsSold: number;
  totalRevenue: number;
  totalProfit: number;
}

export interface ScanOutcome {
  success: boolean;
  errorCode: string | null;
  errorMessage: string | null;
  updatedStats: OperationStats | null;
  kpi: KpiResult | null;
  sale: SaleEntry | null;
}

export interface AuxiliaryTask {
  id: number;
  code: string;
  name: string;
  isMicroTask: boolean;
  fixedMinutes: number;
  requiresApproval: boolean;
  isActive: boolean;
}

export interface AuxiliaryWorkLog {
  id: number;
  shiftId: number;
  employeeId: number;
  taskId: number;
  startedAt: string;
  endedAt: string | null;
  durationMinutes: number;
  status: string;
  approvedBy: string | null;
}

export interface ShiftKpiSummary {
  employeeId: number;
  shiftHours: number;
  productionHours: number;
  approvedAuxiliaryHours: number;
  pendingAuxiliaryHours: number;
  earnedHours: number;
  weightedEarnedHours: number;
  totalGoodQty: number;
  totalDefectQty: number;
  qualityFactor: number;
  shiftEfficiency: number;
  kpiMultiplier: number;
}

export interface BoardRowDto {
  employeeId: number;
  badgeCode: string;
  employeeName: string;
  operationId: number;
  operationCode: string;
  operationName: string;
  goodQty: number;
  defectQty: number;
  palletsCount: number;
  kpiScore: number;
  executionRate: number;
  qualityFactor: number;
  lastScanAt: string;
}

export interface EmployeePayrollRowDto {
  employeeId: number;
  badgeCode: string;
  employeeName: string;
  summary: ShiftKpiSummary;
  estimatedPay: number | null;
}

export interface ShiftBoardResponse {
  activeShift: Shift;
  rows: BoardRowDto[];
  salesSummary: SalesSummary;
  employeeSummaries: EmployeePayrollRowDto[] | null;
}

export interface ShiftPayrollResponse {
  activeShift: Shift;
  timeBoxPolicy: string;
  allowedAutoAuxiliaryMinutes: number;
  employees: EmployeePayrollRowDto[];
}

export interface CreateScanPayload {
  badgeCode: string;
  operationCode: string;
  palletQrCode: string;
  defectQty: number;
  goodQty?: number;
  defectReasonCode?: string;
}

export interface CreateEmployeePayload {
  badgeCode: string;
  fullName: string;
  defaultShiftId: number | null;
  roleTitle: string;
  systemRole: SystemRole;
}

export interface UpdateEmployeeRolePayload {
  systemRole: SystemRole;
  isActive?: boolean;
  roleTitle?: string;
}

export interface VerifyRoleResponse {
  authorized: boolean;
  role: SystemRole;
}

export interface HourlyScanBucket {
  hourStart: string;
  goodQty: number;
  defectQty: number;
  scansCount: number;
}

export interface PalletStatusSummary {
  inProduction: number;
  packed: number;
  sold: number;
  scrapped: number;
}

export interface OperationThroughputDto {
  operationId: number;
  operationCode: string;
  operationName: string;
  goodQty: number;
  defectQty: number;
  palletsCount: number;
}

export interface ShiftAnalyticsResponse {
  activeShift: Shift;
  elapsedShiftHours: number;
  standardShiftHours: number;
  overallEfficiency: number;
  overallQualityFactor: number;
  totalGoodQty: number;
  totalDefectQty: number;
  totalEarnedHours: number;
  activeWorkersCount: number;
  palletStatuses: PalletStatusSummary;
  hourlyBuckets: HourlyScanBucket[];
  operationBreakdown: OperationThroughputDto[];
  employeePerformance: EmployeePayrollRowDto[];
  salesSummary: SalesSummary;
}

export interface CreateWorkstationTypePayload {
  code: string;
  name: string;
}

export interface CreateProductPayload {
  sku: string;
  name: string;
  unitCost: number;
  salePrice: number;
  routeSteps?: RouteStepInput[];
}

export interface ProductWithRouteResponse {
  product: Product;
  routeSteps: ProductRouteStep[];
}

export interface CreateOperationPayload {
  code: string;
  name: string;
  normPerHour: number;
  kpiWeight: number;
  isPacking: boolean;
  isFinalSale: boolean;
  workstationTypeId?: number | null;
}

export interface CreatePalletPayload {
  qrCode: string;
  productId: number;
  plannedQty: number;
}

export interface TsplPrinterStatusResponse {
  serverRfcommSupported: boolean;
  defaultBluetoothMac: string;
}

export interface TsplPrintResponse {
  bytesSent: number;
  bluetoothMac: string;
}

export interface FactoryProfile {
  presetName: string;
  payPolicy: string;
  shiftTimePolicy: string;
  defectPolicy: string;
  palletFlowPolicy: string;
  scanRulePolicy: string;
  enableRework: boolean;
  allowPartialPalletScans: boolean;
  requireDefectReason: boolean;
  enablePersonalCheckIn: boolean;
  enableShopDowntime: boolean;
  enableScanReversal: boolean;
}

export interface RecentScanEvent {
  id: number;
  shiftId: number;
  employeeId: number;
  badgeCode: string;
  employeeName: string;
  operationId: number;
  operationCode: string;
  palletId: number;
  palletQrCode: string;
  goodQty: number;
  defectQty: number;
  eventType: string;
  reversedEventId: number | null;
  reasonCode: string | null;
  scannedAt: string;
  isReversed: boolean;
}

export interface ReverseScanResponse {
  success: boolean;
  errorCode: string | null;
  errorMessage: string | null;
  reversalEventId: number | null;
  reversedEventId: number | null;
  shiftId: number | null;
}

export interface EmployeeShiftAttendance {
  id: number;
  shiftId: number;
  employeeId: number;
  checkedInAt: string;
  checkedOutAt: string | null;
}

export interface ShopDowntimeLog {
  id: number;
  shiftId: number;
  workstationTypeId: number | null;
  reasonCode: string;
  reasonText: string;
  startedAt: string;
  endedAt: string | null;
  startedBy: string;
  endedBy: string | null;
  status: string;
}

export interface StartDowntimePayload {
  workstationTypeId: number | null;
  reasonCode: string;
  reasonText: string;
  startedBy: string;
}

export interface ReworkQueueItem {
  id: number;
  palletId: number;
  palletQrCode: string;
  sourceScanEventId: number;
  operationId: number;
  operationCode: string;
  qty: number;
  defectReasonCode: string | null;
  status: string;
  resolvedBy: string | null;
  createdAt: string;
  resolvedAt: string | null;
}

export interface ReworkResolutionResponse {
  success: boolean;
  errorCode: string | null;
  errorMessage: string | null;
  item: ReworkQueueItem | null;
  returnScanEventId: number | null;
}
