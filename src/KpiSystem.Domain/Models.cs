namespace KpiSystem.Domain;

public sealed record Product(
    int Id,
    string Sku,
    string Name,
    decimal UnitCost,
    decimal SalePrice);

public sealed record Shift(
    int Id,
    int ShiftOrder,
    string Name,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    bool IsActive);

public static class SystemRoles
{
    public const string Worker = "worker";
    public const string Supervisor = "supervisor";
    public const string Admin = "admin";
    public const string Director = "director";

    public static bool IsValid(string? role) =>
        role is Worker or Supervisor or Admin or Director;

    public static string Normalize(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            return Worker;
        }

        var normalized = role.Trim().ToLowerInvariant();
        return IsValid(normalized) ? normalized : string.Empty;
    }
}

public sealed record Employee(
    int Id,
    string FullName,
    string BadgeCode,
    int? DefaultShiftId,
    string RoleTitle,
    bool IsActive = true,
    string QrToken = "",
    string SystemRole = SystemRoles.Worker);

public sealed record HourlyScanBucket(
    DateTimeOffset HourStart,
    decimal GoodQty,
    decimal DefectQty,
    int ScansCount);

public sealed record PalletStatusSummary(
    int InProduction,
    int Packed,
    int Sold,
    int Scrapped);

public sealed record WorkstationType(
    int Id,
    string Code,
    string Name,
    bool IsActive = true);

public sealed record ProductRouteStep(
    int Id,
    int ProductId,
    int OperationId,
    int StepOrder,
    string OperationCode = "",
    string OperationName = "",
    int? WorkstationTypeId = null,
    string? WorkstationTypeCode = null,
    string? WorkstationTypeName = null);

public sealed record Operation(
    int Id,
    string Code,
    string Name,
    int SequenceOrder,
    decimal NormPerHour,
    decimal KpiWeight,
    bool IsPacking = false,
    bool IsFinalSale = false,
    int Version = 1,
    bool IsActive = true,
    int? MinSecondsBetweenScans = null,
    int? WorkstationTypeId = null,
    string? WorkstationTypeCode = null,
    string? WorkstationTypeName = null);

public sealed record Pallet(
    int Id,
    string QrCode,
    int ProductId,
    decimal PlannedQty,
    string Status,
    int LastCompletedOrder = 0,
    decimal? AvailableQty = null)
{
    public decimal EffectiveAvailableQty => AvailableQty ?? PlannedQty;
}

public sealed record OperationStats(
    decimal GoodQty,
    decimal DefectQty,
    int PalletsCount,
    DateTimeOffset LastScanAt);

public sealed record ShiftBoardRow(
    int EmployeeId,
    int OperationId,
    decimal GoodQty,
    decimal DefectQty,
    int PalletsCount,
    DateTimeOffset LastScanAt);

public sealed record KpiResult(
    decimal ExecutionRate,
    decimal QualityFactor,
    decimal Score);

public sealed record SaleEntry(
    long Id,
    long ScanEventId,
    int PalletId,
    int ProductId,
    int ShiftId,
    decimal SoldQty,
    decimal UnitCost,
    decimal UnitPrice,
    decimal Revenue,
    decimal Profit,
    DateTimeOffset SoldAt);

public sealed record SalesSummary(
    int SoldPallets,
    decimal TotalUnitsSold,
    decimal TotalRevenue,
    decimal TotalProfit);

public sealed record ScanOutcome(
    bool Success,
    string? ErrorCode,
    string? ErrorMessage,
    OperationStats? UpdatedStats,
    KpiResult? Kpi,
    SaleEntry? Sale);

public sealed record AuxiliaryTask(
    int Id,
    string Code,
    string Name,
    bool IsMicroTask,
    decimal FixedMinutes,
    bool RequiresApproval,
    bool IsActive = true);

public sealed record AuxiliaryWorkLog(
    long Id,
    int ShiftId,
    int EmployeeId,
    int TaskId,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    decimal DurationMinutes,
    string Status,
    string? ApprovedBy);

public sealed record OperationWorkEntry(
    Operation Operation,
    OperationStats Stats);

public sealed record ShiftKpiSummary(
    int EmployeeId,
    decimal ShiftHours,
    decimal ProductionHours,
    decimal ApprovedAuxiliaryHours,
    decimal PendingAuxiliaryHours,
    decimal EarnedHours,
    decimal WeightedEarnedHours,
    decimal TotalGoodQty,
    decimal TotalDefectQty,
    decimal QualityFactor,
    decimal ShiftEfficiency,
    decimal KpiMultiplier);

public sealed record EmployeeShiftAttendance(
    long Id,
    int ShiftId,
    int EmployeeId,
    DateTimeOffset CheckedInAt,
    DateTimeOffset? CheckedOutAt);

public sealed record ShopDowntimeLog(
    long Id,
    int ShiftId,
    int? WorkstationTypeId,
    string ReasonCode,
    string ReasonText,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    string StartedBy,
    string? EndedBy,
    string Status);

public sealed record ReworkQueueItem(
    long Id,
    int PalletId,
    string PalletQrCode,
    long SourceScanEventId,
    int OperationId,
    string OperationCode,
    decimal Qty,
    string? DefectReasonCode,
    string Status,
    string? ResolvedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

public sealed record RecentScanEventDto(
    long Id,
    int ShiftId,
    int EmployeeId,
    string BadgeCode,
    string EmployeeName,
    int OperationId,
    string OperationCode,
    int PalletId,
    string PalletQrCode,
    decimal GoodQty,
    decimal DefectQty,
    string EventType,
    long? ReversedEventId,
    string? ReasonCode,
    DateTimeOffset ScannedAt,
    bool IsReversed);
