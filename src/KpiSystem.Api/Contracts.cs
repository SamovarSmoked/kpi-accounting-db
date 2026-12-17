using KpiSystem.Domain;

namespace KpiSystem.Api;

public sealed record ScanHttpRequest(
    string BadgeCode,
    string OperationCode,
    string PalletQrCode,
    decimal DefectQty = 0m,
    decimal? OverrideGoodQty = null);

public sealed record CreateEmployeeRequest(
    string BadgeCode,
    string FullName,
    int? DefaultShiftId = null,
    string RoleTitle = "Оператор");

public sealed record CreateOperationRequest(
    string Code,
    string Name,
    decimal NormPerHour,
    decimal KpiWeight = 1.000m,
    bool IsPacking = false,
    bool IsFinalSale = false);

public sealed record CreatePalletRequest(
    string QrCode,
    int ProductId,
    decimal PlannedQty);

public sealed record UpdateProductPriceRequest(decimal SalePrice);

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

public sealed record ShiftBoardResponse(
    Shift ActiveShift,
    IReadOnlyList<BoardRowDto> Rows,
    SalesSummary SalesSummary);

public sealed record BoardUpdateNotification(
    int ShiftId,
    string BadgeCode,
    string OperationCode,
    string PalletQrCode,
    ScanOutcome Outcome);
