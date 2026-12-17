using System.Collections.Concurrent;
using KpiSystem.Domain;

namespace KpiSystem.Storage;

public interface IShiftBoardCache
{
    int ActiveShiftId { get; }
    OperationStats ApplyScan(int shiftId, int employeeId, int operationId, decimal goodQty, decimal defectQty, DateTimeOffset scannedAt);
    IReadOnlyDictionary<int, OperationStats> GetEmployeeStats(int employeeId);
    IReadOnlyDictionary<int, IReadOnlyDictionary<int, OperationStats>> GetBoardSnapshot();
    void ResetForShift(int newShiftId);
    void WarmUp(int shiftId, IEnumerable<ShiftBoardRow> rows);
}

public sealed class ShiftBoardCache : IShiftBoardCache
{
    private readonly object _lifecycleLock = new();
    private volatile int _activeShiftId;
    private ConcurrentDictionary<int, ConcurrentDictionary<int, OperationStats>> _board = new();

    public ShiftBoardCache(int activeShiftId = 1)
    {
        if (activeShiftId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(activeShiftId));
        }

        _activeShiftId = activeShiftId;
    }

    public int ActiveShiftId => _activeShiftId;

    public OperationStats ApplyScan(
        int shiftId,
        int employeeId,
        int operationId,
        decimal goodQty,
        decimal defectQty,
        DateTimeOffset scannedAt)
    {
        if (shiftId != _activeShiftId)
        {
            throw new InvalidOperationException($"Shift {shiftId} is not active. Current shift is {_activeShiftId}.");
        }

        if (employeeId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(employeeId));
        }

        if (operationId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(operationId));
        }

        if (goodQty < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(goodQty));
        }

        if (defectQty < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(defectQty));
        }

        var currentBoard = _board;
        var employeeOperations = currentBoard.GetOrAdd(
            employeeId,
            static _ => new ConcurrentDictionary<int, OperationStats>());

        return employeeOperations.AddOrUpdate(
            operationId,
            _ => new OperationStats(goodQty, defectQty, 1, scannedAt),
            (_, existing) => new OperationStats(
                existing.GoodQty + goodQty,
                existing.DefectQty + defectQty,
                existing.PalletsCount + 1,
                scannedAt > existing.LastScanAt ? scannedAt : existing.LastScanAt));
    }

    public IReadOnlyDictionary<int, OperationStats> GetEmployeeStats(int employeeId)
    {
        var currentBoard = _board;
        if (!currentBoard.TryGetValue(employeeId, out var operations))
        {
            return new Dictionary<int, OperationStats>();
        }

        return operations.ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    public IReadOnlyDictionary<int, IReadOnlyDictionary<int, OperationStats>> GetBoardSnapshot()
    {
        var currentBoard = _board;
        var snapshot = new Dictionary<int, IReadOnlyDictionary<int, OperationStats>>();

        foreach (var employeeEntry in currentBoard)
        {
            snapshot[employeeEntry.Key] = employeeEntry.Value.ToDictionary(
                pair => pair.Key,
                pair => pair.Value);
        }

        return snapshot;
    }

    public void ResetForShift(int newShiftId)
    {
        if (newShiftId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newShiftId));
        }

        lock (_lifecycleLock)
        {
            _board = new ConcurrentDictionary<int, ConcurrentDictionary<int, OperationStats>>();
            _activeShiftId = newShiftId;
        }
    }

    public void WarmUp(int shiftId, IEnumerable<ShiftBoardRow> rows)
    {
        if (shiftId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(shiftId));
        }

        ArgumentNullException.ThrowIfNull(rows);

        var nextBoard = new ConcurrentDictionary<int, ConcurrentDictionary<int, OperationStats>>();

        foreach (var row in rows)
        {
            var employeeOperations = nextBoard.GetOrAdd(
                row.EmployeeId,
                static _ => new ConcurrentDictionary<int, OperationStats>());

            employeeOperations[row.OperationId] = new OperationStats(
                row.GoodQty,
                row.DefectQty,
                row.PalletsCount,
                row.LastScanAt);
        }

        lock (_lifecycleLock)
        {
            _board = nextBoard;
            _activeShiftId = shiftId;
        }
    }
}
