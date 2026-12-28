namespace Issue1587;

[TestFixture]
public class CancellationTests
{
    [Test]
    public async Task LongRunningTest()
    {
        var token = TestContext.CurrentContext.CancellationToken;
        File.AppendAllText(
            @"C:\Temp\nunit-cancel.log",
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
                @"C:\Temp\nunit-cancel.log",
                "Test finally executed\n");
        }
    }

    [TearDown]
    public void TearDown()
    {
        File.AppendAllText(
            @"C:\Temp\nunit-cancel.log",
            "TearDown executed\n");
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        File.AppendAllText(
            @"C:\Temp\nunit-cancel.log",
            "OneTimeTearDown executed\n");
    }
}
