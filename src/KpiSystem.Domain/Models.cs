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

public sealed record Employee(
    int Id,
    string FullName,
    string BadgeCode,
    int? DefaultShiftId,
    string RoleTitle,
    bool IsActive = true);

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
    bool IsActive = true);

public sealed record Pallet(
    int Id,
    string QrCode,
    int ProductId,
    decimal PlannedQty,
    string Status);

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
