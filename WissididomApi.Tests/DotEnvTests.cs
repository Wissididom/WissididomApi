namespace WissididomApi.Tests;

public class DotEnvTests
{
    [Fact]
    public void Load_SplitsOnTheFirstEquals_AndSkipsCommentsAndBlankLines()
    {
        var prefix = "DOTENV_TEST_" + Guid.NewGuid().ToString("N")[..8];
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(file,
            [
                $"{prefix}_PLAIN=value",
                "",
                $"# {prefix}_COMMENTED=http://localhost:4317",
                $"{prefix}_HEADERS=Authorization=Bearer abc",
                $"  {prefix}_SPACED = spaced  ",
                $"{prefix}_EMPTY=",
                "no separator",
            ]);

            DotEnv.Load(file);

            Assert.Equal("value", Environment.GetEnvironmentVariable($"{prefix}_PLAIN"));
            Assert.Equal("Authorization=Bearer abc", Environment.GetEnvironmentVariable($"{prefix}_HEADERS"));
            Assert.Equal("spaced", Environment.GetEnvironmentVariable($"{prefix}_SPACED"));
            Assert.Null(Environment.GetEnvironmentVariable($"{prefix}_EMPTY"));
            Assert.Null(Environment.GetEnvironmentVariable($"# {prefix}_COMMENTED"));
            Assert.Null(Environment.GetEnvironmentVariable($"{prefix}_COMMENTED"));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Load_IgnoresMissingFile()
    {
        DotEnv.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), ".env"));
    }
}
