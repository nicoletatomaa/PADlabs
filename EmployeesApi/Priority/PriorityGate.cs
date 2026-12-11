namespace EmployeesApi.Priority;

public enum RequestPriority { High = 0, Normal = 1, Low = 2 }

// Limitează numărul de cereri procesate simultan. Când toate locurile sunt ocupate,
// cererile intră într-o coadă cu prioritate: High iese primul, apoi Normal, apoi Low.
// La prioritate egală se păstrează ordinea sosirii (FIFO) prin numărul de secvență.
public class PriorityGate
{
    private readonly int _maxConcurrent;
    private readonly object _sync = new();
    private readonly PriorityQueue<TaskCompletionSource<bool>, (int Priority, long Sequence)> _queue = new();
    private int _running;
    private long _sequence;

    public PriorityGate(int maxConcurrent) => _maxConcurrent = maxConcurrent;

    public Task WaitAsync(RequestPriority priority, CancellationToken ct)
    {
        lock (_sync)
        {
            if (_running < _maxConcurrent)
            {
                _running++;
                return Task.CompletedTask;
            }

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _queue.Enqueue(tcs, ((int)priority, _sequence++));
            ct.Register(() => tcs.TrySetCanceled(ct));
            return tcs.Task;
        }
    }

    public void Release()
    {
        lock (_sync)
        {
            while (_queue.TryDequeue(out var next, out _))
            {
                // locul trece direct la următoarea cerere din coadă
                if (next.TrySetResult(true)) return;
            }
            _running--;
        }
    }
}
