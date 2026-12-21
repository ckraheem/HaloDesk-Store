using HaloDesk.Core.Files;

namespace HaloDesk.Core.Tests.Files;

public class BatchRunnerTests
{
    [Fact]
    public async Task Runs_every_item_and_collects_outputs()
    {
        var result = await BatchRunner.RunAsync(
            Enumerable.Range(1, 10).ToList(),
            (i, _) => Task.FromResult<IReadOnlyList<string>>([$"out{i}"]),
            i => $"item{i}",
            4,
            null,
            TestContext.Current.CancellationToken);

        result.Outputs.Should().HaveCount(10);
        result.Errors.Should().BeEmpty();
        result.Succeeded.Should().Be(10);
        result.Cancelled.Should().BeFalse();
    }

    [Fact]
    public async Task Never_exceeds_the_parallelism_limit()
    {
        var current = 0;
        var peak = 0;

        await BatchRunner.RunAsync(
            Enumerable.Range(0, 30).ToList(),
            async (_, ct) =>
            {
                var now = Interlocked.Increment(ref current);
                InterlockedMax(ref peak, now);
                await Task.Delay(10, ct);
                Interlocked.Decrement(ref current);
                return [];
            },
            i => i.ToString(System.Globalization.CultureInfo.InvariantCulture),
            3,
            null,
            TestContext.Current.CancellationToken);

        peak.Should().BeInRange(1, 3);
    }

    [Fact]
    public async Task Failures_are_collected_and_the_batch_continues()
    {
        var progress = new List<BatchProgress>();

        var result = await BatchRunner.RunAsync(
            Enumerable.Range(1, 5).ToList(),
            (i, _) => i % 2 == 0 ? throw new InvalidOperationException("bad file") : Task.FromResult<IReadOnlyList<string>>([$"o{i}"]),
            i => $"f{i}.png",
            1,
            new SyncProgress(progress.Add),
            TestContext.Current.CancellationToken);

        result.Outputs.Should().HaveCount(3);
        result.Errors.Should().BeEquivalentTo(["f2.png: bad file", "f4.png: bad file"]);
        progress.Last().Should().Be(new BatchProgress(5, 2, 5));
    }

    [Fact]
    public async Task Cancellation_skips_items_not_yet_started()
    {
        using var cts = new CancellationTokenSource();

        var result = await BatchRunner.RunAsync(
            Enumerable.Range(1, 20).ToList(),
            (i, _) =>
            {
                if (i == 3)
                {
                    cts.Cancel();
                }

                return Task.FromResult<IReadOnlyList<string>>([$"o{i}"]);
            },
            i => $"f{i}",
            1,
            null,
            cts.Token);

        result.Cancelled.Should().BeTrue();
        result.Outputs.Should().HaveCount(3);
        result.Skipped.Should().Be(17);
    }

    [Fact]
    public void Default_parallelism_leaves_one_core_free() =>
        BatchRunner.DefaultParallelism.Should().Be(Math.Max(1, Environment.ProcessorCount - 1));

    private static void InterlockedMax(ref int target, int value)
    {
        int initial;
        do
        {
            initial = target;
            if (value <= initial)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref target, value, initial) != initial);
    }

    private sealed class SyncProgress(Action<BatchProgress> report) : IProgress<BatchProgress>
    {
        public void Report(BatchProgress value) => report(value);
    }
}
