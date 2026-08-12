using Microsoft.Extensions.Logging;

namespace ClassGuard.Services;

internal sealed class ClassGuardPendingCheck
{
    private readonly ILogger<ClassGuardPendingCheck> _logger;
    private readonly Func<TimeSpan, CancellationToken, Task> _delayAsync;
    private readonly object _sync = new();

    private CancellationTokenSource? _pendingCancellation;
    private Task? _pendingTask;

    public ClassGuardPendingCheck(ILogger<ClassGuardPendingCheck> logger)
        : this(logger, Task.Delay)
    {
    }

    internal ClassGuardPendingCheck(
        ILogger<ClassGuardPendingCheck> logger,
        Func<TimeSpan, CancellationToken, Task> delayAsync)
    {
        _logger = logger;
        _delayAsync = delayAsync;
    }

    internal bool HasPendingCheck
    {
        get
        {
            lock (_sync)
            {
                return _pendingTask is not null;
            }
        }
    }

    public void Schedule(
        TimeSpan delay,
        Func<CancellationToken, Task> action,
        string triggerDescription)
    {
        var cancellation = new CancellationTokenSource();
        lock (_sync)
        {
            TryCancel(_pendingCancellation);
            _pendingCancellation = cancellation;
            _pendingTask = RunAsync(delay, action, triggerDescription, cancellation);
        }

        _logger.LogInformation(
            "已安排离班检查：{TriggerDescription}，将在 {DelaySeconds} 秒后执行。",
            triggerDescription,
            delay.TotalSeconds);
    }

    public bool Cancel(string reason)
    {
        CancellationTokenSource? cancellation;
        lock (_sync)
        {
            cancellation = _pendingCancellation;
        }

        if (cancellation is null)
        {
            return false;
        }

        _logger.LogInformation("取消待执行的离班检查：{Reason}。", reason);
        TryCancel(cancellation);
        return true;
    }

    public async Task CancelAndWaitAsync(string reason, CancellationToken cancellationToken)
    {
        Task? pendingTask;
        CancellationTokenSource? pendingCancellation;

        lock (_sync)
        {
            pendingTask = _pendingTask;
            pendingCancellation = _pendingCancellation;
        }

        if (pendingTask is null)
        {
            return;
        }

        _logger.LogInformation("取消待执行的离班检查：{Reason}。", reason);
        TryCancel(pendingCancellation);
        await pendingTask.WaitAsync(cancellationToken);
    }

    internal Task WaitForIdleAsync()
    {
        lock (_sync)
        {
            return _pendingTask ?? Task.CompletedTask;
        }
    }

    private async Task RunAsync(
        TimeSpan delay,
        Func<CancellationToken, Task> action,
        string triggerDescription,
        CancellationTokenSource cancellation)
    {
        try
        {
            // 确保 Schedule 先完成任务登记，即使延时为 0 秒也不会留下过期状态。
            await Task.Yield();
            await _delayAsync(delay, cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            await action(cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            _logger.LogDebug("离班检查已取消：{TriggerDescription}。", triggerDescription);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "执行离班检查时发生错误：{TriggerDescription}。", triggerDescription);
        }
        finally
        {
            lock (_sync)
            {
                if (ReferenceEquals(_pendingCancellation, cancellation))
                {
                    _pendingCancellation = null;
                    _pendingTask = null;
                }
            }

            cancellation.Dispose();
        }
    }

    private static void TryCancel(CancellationTokenSource? cancellation)
    {
        try
        {
            cancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // 任务恰好已完成并释放，视为已经取消。
        }
    }
}
