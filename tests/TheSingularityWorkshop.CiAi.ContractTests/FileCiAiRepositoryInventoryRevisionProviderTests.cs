using System.Globalization;
using System.Text;
using TheSingularityWorkshop.CiAi;

internal static class FileCiAiRepositoryInventoryRevisionProviderTests
{
    public static async Task RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(),
            "ciai-inventory-revision-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "revision.txt");
            var provider = new FileCiAiRepositoryInventoryRevisionProvider(path);

            Assert(await provider.GetNextRevisionAsync() == 1,
                "a new inventory scope must begin at revision one");
            Assert(await provider.GetNextRevisionAsync() == 2,
                "successive observations must receive increasing revisions");
            Assert(File.ReadAllText(path, Encoding.ASCII) == "2",
                "the latest revision must be durably persisted");

            var restartedProvider = new FileCiAiRepositoryInventoryRevisionProvider(path);
            Assert(await restartedProvider.GetNextRevisionAsync() == 3,
                "a new provider instance must continue the persisted revision sequence");

            foreach (var corruptValue in new[] { "not-a-revision", "0", "-1", "", "9223372036854775808" })
            {
                File.WriteAllText(path, corruptValue, Encoding.ASCII);
                await ThrowsAsync<InvalidDataException>(
                    async () => await provider.GetNextRevisionAsync());
                Assert(File.ReadAllText(path, Encoding.ASCII) == corruptValue,
                    "corrupt revision state must not be silently reset or overwritten");
            }

            File.WriteAllText(path, long.MaxValue.ToString(CultureInfo.InvariantCulture), Encoding.ASCII);
            await ThrowsAsync<OverflowException>(
                async () => await provider.GetNextRevisionAsync());
            Assert(File.ReadAllText(path, Encoding.ASCII) == long.MaxValue.ToString(CultureInfo.InvariantCulture),
                "revision overflow must not wrap or replace the durable maximum");

            var cancelledPath = Path.Combine(root, "cancelled.txt");
            var cancelledProvider = new FileCiAiRepositoryInventoryRevisionProvider(cancelledPath);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await ThrowsAsync<OperationCanceledException>(
                async () => await cancelledProvider.GetNextRevisionAsync(cancellation.Token));
            Assert(!File.Exists(cancelledPath) && !File.Exists(cancelledPath + ".lock"),
                "pre-cancelled revision allocation must not create durable state");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }

        Console.WriteLine("PASS: 18 file-backed repository inventory revision checks.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task ThrowsAsync<TException>(Func<Task> action) where TException : Exception
    {
        try { await action(); }
        catch (TException) { return; }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
    }
}
