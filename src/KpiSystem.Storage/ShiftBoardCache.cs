using System.Collections.Concurrent;
using KpiSystem.Domain;

namespace KpiSystem.Storage;

public interface IShiftBoardCache
{
    int ActiveShiftId { get; }
    OperationStats ApplyScan(int shiftId, int employeeId, int operationId, decimal goodQty, decimal defectQty, DateTimeOffset scannedAt);
    OperationStats? TryApplyScan(int shiftId, int employeeId, int operationId, decimal goodQty, decimal defectQty, DateTimeOffset scannedAt);
    IReadOnlyDictionary<int, OperationStats> GetEmployeeStats(int employeeId);
    IReadOnlyDictionary<int, IReadOnlyDictionary<int, OperationStats>> GetBoardSnapshot();
    void ResetForShift(int newShiftId);
    void WarmUp(int shiftId, IEnumerable<ShiftBoardRow> rows);
}

public sealed class ShiftBoardCache : IShiftBoardCache
{
    private readonly ReaderWriterLockSlim _lifecycleLock = new();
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
        var updated = TryApplyScan(shiftId, employeeId, operationId, goodQty, defectQty, scannedAt);
        return updated ?? throw new InvalidOperationException($"Shift {shiftId} is not active. Current shift is {_activeShiftId}.");
    }

    public OperationStats? TryApplyScan(
        int shiftId,
        int employeeId,
        int operationId,
        decimal goodQty,
        decimal defectQty,
        DateTimeOffset scannedAt)
    {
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

        _lifecycleLock.EnterReadLock();
        try
        {
            if (shiftId != _activeShiftId)
            {
                return null;
            }

            var employeeOperations = _board.GetOrAdd(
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
        finally
        {
            _lifecycleLock.ExitReadLock();
        }
    }

    public IReadOnlyDictionary<int, OperationStats> GetEmployeeStats(int employeeId)
    {
        _lifecycleLock.EnterReadLock();
        try
        {
            if (!_board.TryGetValue(employeeId, out var operations))
            {
                return new Dictionary<int, OperationStats>();
            }

            return operations.ToDictionary(pair => pair.Key, pair => pair.Value);
        }
        finally
        {
            _lifecycleLock.ExitReadLock();
        }
    }

    public IReadOnlyDictionary<int, IReadOnlyDictionary<int, OperationStats>> GetBoardSnapshot()
    {
        _lifecycleLock.EnterReadLock();
        try
        {
            var snapshot = new Dictionary<int, IReadOnlyDictionary<int, OperationStats>>();

            foreach (var employeeEntry in _board)
            {
                snapshot[employeeEntry.Key] = employeeEntry.Value.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value);
            }

            return snapshot;
        }
        finally
        {
            _lifecycleLock.ExitReadLock();
        }
    }

    public void ResetForShift(int newShiftId)
    {
        if (newShiftId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newShiftId));
        }

        _lifecycleLock.EnterWriteLock();
        try
        {
            _board = new ConcurrentDictionary<int, ConcurrentDictionary<int, OperationStats>>();
            _activeShiftId = newShiftId;
        }
        finally
        {
            _lifecycleLock.ExitWriteLock();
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

        _lifecycleLock.EnterWriteLock();
        try
        {
            _board = nextBoard;
            _activeShiftId = shiftId;
        }
        finally
        {
            _lifecycleLock.ExitWriteLock();
        }
    }
}
