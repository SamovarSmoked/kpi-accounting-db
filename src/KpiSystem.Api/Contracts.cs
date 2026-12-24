using KpiSystem.Domain;

namespace KpiSystem.Api;

public sealed record ScanHttpRequest(
    string BadgeCode,
    string OperationCode,
    string PalletQrCode,
    decimal DefectQty = 0m,
    decimal? GoodQty = null,
    string? DefectReasonCode = null);

public sealed record ReverseScanRequest(
    string ReasonCode,
    string ReversedBy);

public sealed record AttendanceBadgeRequest(
    string BadgeCode);

public sealed record StartDowntimeRequest(
    int? WorkstationTypeId,
    string ReasonCode,
    string ReasonText,
    string StartedBy);

public sealed record StopDowntimeRequest(
    string EndedBy);

public sealed record ResolveReworkRequest(
    bool Repaired,
    string ResolvedBy);

public sealed record PublicEmployeeDto(
    int Id,
    string FullName,
    string BadgeCode,
    int? DefaultShiftId,
    string RoleTitle,
    bool IsActive,
    string SystemRole = SystemRoles.Worker);

public sealed record VerifySupervisorPinRequest(string Pin);

public sealed record VerifyRolePinRequest(
    string Pin,
    string RequiredRole = SystemRoles.Supervisor);

public sealed record CreateEmployeeRequest(
    string BadgeCode,
    string FullName,
    int? DefaultShiftId = null,
    string RoleTitle = "Оператор",
    string SystemRole = SystemRoles.Worker);

public sealed record UpdateEmployeeRoleRequest(
    string SystemRole,
    bool? IsActive = null,
    string? RoleTitle = null);

public sealed record CreateWorkstationTypeRequest(
    string Code,
    string Name);

public sealed record RouteStepInput(
    int OperationId,
    int StepOrder);

public sealed record CreateProductRequest(
    string Sku,
    string Name,
    decimal UnitCost,
    decimal SalePrice,
    IReadOnlyList<RouteStepInput>? RouteSteps = null);

public sealed record UpdateProductRouteRequest(
    IReadOnlyList<RouteStepInput> RouteSteps);

public sealed record ProductWithRouteResponse(
    Product Product,
    IReadOnlyList<ProductRouteStep> RouteSteps);

public sealed record CreateOperationRequest(
    string Code,
    string Name,
    decimal NormPerHour,
    decimal KpiWeight = 1.000m,
    bool IsPacking = false,
    bool IsFinalSale = false,
    int? SequenceOrder = null,
    int? WorkstationTypeId = null);

public sealed record CreatePalletRequest(
    string QrCode,
    int ProductId,
    decimal PlannedQty);

public sealed record UpdateProductPriceRequest(decimal SalePrice);

public sealed record StartAuxiliaryRequest(
    string BadgeCode,
    string TaskCode);

public sealed record StopAuxiliaryRequest(string BadgeCode);

public sealed record MicroTaskRequest(
    string BadgeCode,
    string TaskCode);

public sealed record ApproveAuxiliaryRequest(
    string ApprovedBy,
    bool Approve = true);

public sealed record BoardRowDto(
    int EmployeeId,
    string BadgeCode,
    string EmployeeName,
    int OperationId,
    string OperationCode,
    string OperationName,
    decimal GoodQty,
    decimal DefectQty,
    int PalletsCount,
    decimal KpiScore,
    decimal ExecutionRate,
    decimal QualityFactor,
    DateTimeOffset LastScanAt);

public sealed record EmployeePayrollRowDto(
    int EmployeeId,
    string BadgeCode,
    string EmployeeName,
    ShiftKpiSummary Summary,
    decimal? EstimatedPay);

public sealed record ShiftPayrollResponse(
    Shift ActiveShift,
    string TimeBoxPolicy,
    decimal AllowedAutoAuxiliaryMinutes,
    IReadOnlyList<EmployeePayrollRowDto> Employees);

public sealed record ShiftBoardResponse(
    Shift ActiveShift,
    IReadOnlyList<BoardRowDto> Rows,
    SalesSummary SalesSummary,
    IReadOnlyList<EmployeePayrollRowDto>? EmployeeSummaries = null);

public sealed record BoardUpdateNotification(
    int ShiftId,
    string BadgeCode,
    string OperationCode,
    string PalletQrCode,
    ScanOutcome Outcome);

public sealed record PrintTsplRequest(
    string BluetoothMac,
    string TsplContent);

public sealed record TsplPrinterStatusResponse(
    bool ServerRfcommSupported,
    string DefaultBluetoothMac);

public sealed record OperationThroughputDto(
    int OperationId,
    string OperationCode,
    string OperationName,
    decimal GoodQty,
    decimal DefectQty,
    int PalletsCount);

public sealed record ShiftAnalyticsResponse(
    Shift ActiveShift,
    decimal ElapsedShiftHours,
    decimal StandardShiftHours,
    decimal OverallEfficiency,
    decimal OverallQualityFactor,
    decimal TotalGoodQty,
    decimal TotalDefectQty,
    decimal TotalEarnedHours,
    int ActiveWorkersCount,
    PalletStatusSummary PalletStatuses,
    IReadOnlyList<HourlyScanBucket> HourlyBuckets,
    IReadOnlyList<OperationThroughputDto> OperationBreakdown,
    IReadOnlyList<EmployeePayrollRowDto> EmployeePerformance,
    SalesSummary SalesSummary);
