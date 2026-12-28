namespace Issue1587;

[TestFixture]
public class CancellationTests
{
    // C:\Temp\nunit-cancel.log as in the issue. CI sets NUNIT_CANCEL_LOG, since C:\Temp does not exist on Linux.
    private static readonly string Log =
        Environment.GetEnvironmentVariable("NUNIT_CANCEL_LOG") ?? @"C:\Temp\nunit-cancel.log";

    [Test]
    public async Task LongRunningTest()
    {
        var token = TestContext.CurrentContext.CancellationToken;
        File.AppendAllText(
            Log,
            "Test started\n");

        try
        {
            while (true)
            {
                await Task.Delay(100, token);
            }
        }
        finally
        {
            File.AppendAllText(
                Log,
                "Test finally executed\n");
        }
    }

    [TearDown]
    public void TearDown()
    {
        File.AppendAllText(
            Log,
            "TearDown executed\n");
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        File.AppendAllText(
            Log,
            "OneTimeTearDown executed\n");
    }
}
