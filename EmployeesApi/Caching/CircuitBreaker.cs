namespace EmployeesApi.Caching;

public enum CircuitState { Closed, Open, HalfOpen }

// Closed   -> cererile trec normal; numărăm eșecurile consecutive
// Open     -> după N eșecuri nu mai apelăm Redis deloc, întoarcem direct fallback
// HalfOpen -> după expirarea timpului lăsăm o singură cerere de test
public class CircuitBreaker
{
    private readonly int _failureThreshold;
    private readonly TimeSpan _openDuration;
    private readonly ILogger<CircuitBreaker> _logger;
    private readonly object _sync = new();

    private CircuitState _state = CircuitState.Closed;
    private int _consecutiveFailures;
    private DateTime _openedAtUtc;
    private bool _trialInProgress;

    public CircuitBreaker(int failureThreshold, TimeSpan openDuration, ILogger<CircuitBreaker> logger)
    {
        _failureThreshold = failureThreshold;
        _openDuration = openDuration;
        _logger = logger;
    }

    public CircuitState State
    {
        get { lock (_sync) return _state; }
    }

    public async Task<T> ExecuteAsync<T>(Func<Task<T>> action, T fallback)
    {
        if (!TryAcquire()) return fallback;

        try
        {
            var result = await action();
            OnSuccess();
            return result;
        }
        catch (Exception ex)
        {
            OnFailure(ex);
            return fallback;
        }
    }

    private bool TryAcquire()
    {
        lock (_sync)
        {
            switch (_state)
            {
                case CircuitState.Closed:
                    return true;

                case CircuitState.Open:
                    if (DateTime.UtcNow - _openedAtUtc < _openDuration) return false;
                    _state = CircuitState.HalfOpen;
                    _trialInProgress = true;
                    _logger.LogInformation("Circuit HALF-OPEN: cerere de test spre Redis");
                    return true;

                default:
                    if (_trialInProgress) return false;
                    _trialInProgress = true;
                    return true;
            }
        }
    }

    private void OnSuccess()
    {
        lock (_sync)
        {
            if (_state != CircuitState.Closed)
                _logger.LogInformation("Circuit CLOSED: Redis funcționează din nou");
            _state = CircuitState.Closed;
            _consecutiveFailures = 0;
            _trialInProgress = false;
        }
    }

    private void OnFailure(Exception ex)
    {
        lock (_sync)
        {
            _consecutiveFailures++;
            _trialInProgress = false;

            if (_state == CircuitState.HalfOpen || _consecutiveFailures >= _failureThreshold)
            {
                if (_state != CircuitState.Open)
                    _logger.LogWarning("Circuit OPEN după {Count} eșecuri: {Error}", _consecutiveFailures, ex.Message);
                _state = CircuitState.Open;
                _openedAtUtc = DateTime.UtcNow;
            }
        }
    }
}
