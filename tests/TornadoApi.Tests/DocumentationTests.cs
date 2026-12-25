using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using TornadoApi.Internal;
using Xunit;

namespace TornadoApi.Tests;

/// <summary>Keeps the SDK in line with its README and with the fields documented by the API.</summary>
public class DocumentationTests
{
    [Fact]
    public void EveryVersionInTheReadmeIsTheVersionOfTheSdk()
    {
        var readme = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "README.md"));
        var versions = Regex.Matches(readme, @"\b\d+\.\d+\.\d+\b").Select(m => m.Value).ToArray();

        Assert.Contains($"--branch v{TornadoClient.SdkVersion} ", readme);
        Assert.Contains($"--version {TornadoClient.SdkVersion}\n", readme.ReplaceLineEndings("\n"));
        Assert.All(versions, version => Assert.Equal(TornadoClient.SdkVersion, version));
        Assert.Equal(TornadoClient.SdkVersion, typeof(TornadoClient).Assembly.GetName().Version!.ToString(3));
    }

    [Fact]
    public void TheReadmeNamesTheTestedVersionOfTheResiliencePackage()
    {
        var readme = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "README.md"));
        var tested = FileVersionInfo.GetVersionInfo(
            typeof(Microsoft.Extensions.Http.Resilience.HttpRetryStrategyOptions).Assembly.Location).ProductVersion!;

        Assert.Contains($"(version {string.Join('.', tested.Split('.')[..2])} or later;", readme);
    }

    [Theory]
    [InlineData("job")]
    [InlineData("job_list")]
    [InlineData("create")]
    [InlineData("bulk")]
    [InlineData("retry")]
    [InlineData("batch")]
    [InlineData("cancel")]
    public void EveryDocumentedFieldHasATypedProperty(string response)
    {
        var json = TornadoJsonContext.Default;
        JsonTypeInfo[] types = response switch
        {
            "job" => [json.Job],
            "job_list" => [json.JobList, json.Job],
            "create" => [json.CreateJobResponse],
            "bulk" => [json.BulkJobsResponse],
            "retry" => [json.RetryJobResponse],
            "batch" => [json.Batch],
            _ => [json.CancelJobResponse],
        };
        // Copied from the API reference: a field missing here would only be readable in AdditionalProperties.
        using var fields = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "documented_fields.json")));
        var documented = fields.RootElement.GetProperty(response).EnumerateArray().Select(field => field.GetString()!);

        var read = types.SelectMany(type => type.Properties).Where(p => !p.IsExtensionData).Select(p => p.Name);

        Assert.Empty(documented.Except(read));
    }
}
