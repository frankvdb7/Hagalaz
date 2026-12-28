namespace Hagalaz.Services.GameWorld.Tests;

internal static class StoreLockContentionTestHelper
{
    public static async Task AssertCanceledWhileWriterLockIsHeldAsync(
        Func<Task> holdWriterLock,
        TaskCompletionSource enteredWriter,
        TaskCompletionSource releaseWriter,
        params Func<CancellationToken, Task>[] operations)
    {
        var holderTask = Task.Run(holdWriterLock);
        try
        {
            await enteredWriter.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var cts = new CancellationTokenSource();
            var tasks = operations.Select(operation => operation(cts.Token)).ToArray();

            cts.Cancel();

            foreach (var task in tasks)
            {
                await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => task.WaitAsync(TimeSpan.FromSeconds(5)));
            }

            Assert.IsFalse(holderTask.IsCompleted);
        }
        finally
        {
            releaseWriter.TrySetResult();
            await holderTask.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
