using System.Text.Json;
using Scribe.Server;

namespace Scribe.Server.Tests;

public class WorkflowJsonTests
{
    private const string ApiPrompt = """{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}""";
    private const string UiWorkflow = """{"nodes":[{"id":1,"type":"CheckpointLoaderSimple"}],"links":[]}""";

    [Fact]
    public void ParseIntake_Envelope_BothParts()
    {
        var json = $$"""{"Prompt":{{ApiPrompt}},"Workflow":{{UiWorkflow}}}""";
        var (prompt, workflow) = WorkflowJson.ParseIntake(json);
        Assert.False(string.IsNullOrWhiteSpace(prompt));
        Assert.False(string.IsNullOrWhiteSpace(workflow));
        using var promptDoc = JsonDocument.Parse(prompt!);
        Assert.True(WorkflowJson.IsApiPrompt(promptDoc.RootElement));
        using var workflowDoc = JsonDocument.Parse(workflow!);
        Assert.True(WorkflowJson.IsUiWorkflow(workflowDoc.RootElement));
    }

    [Fact]
    public void ParseIntake_Envelope_PromptOnly_CaseInsensitive()
    {
        var json = $$"""{"prompt":{{ApiPrompt}}}""";
        var (prompt, workflow) = WorkflowJson.ParseIntake(json);
        Assert.NotNull(prompt);
        Assert.Null(workflow);
    }

    [Fact]
    public void ParseIntake_ApiPromptOnly()
    {
        var (prompt, workflow) = WorkflowJson.ParseIntake(ApiPrompt);
        Assert.NotNull(prompt);
        Assert.Null(workflow);
    }

    [Fact]
    public void ParseIntake_UiWorkflowOnly()
    {
        var (prompt, workflow) = WorkflowJson.ParseIntake(UiWorkflow);
        Assert.Null(prompt);
        Assert.NotNull(workflow);
    }

    [Fact]
    public void ParseIntake_Garbage_Throws()
    {
        var ex = Assert.Throws<ServerException>(() => WorkflowJson.ParseIntake("""{"hello":"world"}"""));
        Assert.Equal(ErrorCode.WorkflowJsonInvalid, ex.Code);
    }

    [Fact]
    public void ParseIntake_Empty_Throws()
    {
        var ex = Assert.Throws<ServerException>(() => WorkflowJson.ParseIntake("   "));
        Assert.Equal(ErrorCode.WorkflowJsonInvalid, ex.Code);
    }

    [Fact]
    public void IsApiPrompt_RejectsNodesLinks()
    {
        using var doc = JsonDocument.Parse(UiWorkflow);
        Assert.False(WorkflowJson.IsApiPrompt(doc.RootElement));
        Assert.True(WorkflowJson.IsUiWorkflow(doc.RootElement));
    }

    [Fact]
    public void ValidateName_TrimsAndBounds()
    {
        Assert.Equal("hello", WorkflowJson.ValidateName("  hello  "));
        var shortEx = Assert.Throws<ServerException>(() => WorkflowJson.ValidateName("abcd"));
        Assert.Equal(ErrorCode.WorkflowNameInvalid, shortEx.Code);
        var longEx = Assert.Throws<ServerException>(() => WorkflowJson.ValidateName(new string('a', 51)));
        Assert.Equal(ErrorCode.WorkflowNameInvalid, longEx.Code);
    }

    [Fact]
    public void RandomName_UsesWfPrefixAndHex()
    {
        var name = WorkflowJson.RandomName();
        Assert.StartsWith("wf-", name);
        Assert.Equal(11, name.Length); // wf- + 8 hex
        Assert.Matches("^wf-[0-9a-f]{8}$", name);
    }

    [Fact]
    public void BuildEnvelope_OmitsNulls()
    {
        var both = WorkflowJson.BuildEnvelope(ApiPrompt, UiWorkflow);
        using (var doc = JsonDocument.Parse(both))
        {
            Assert.True(doc.RootElement.TryGetProperty("Prompt", out _));
            Assert.True(doc.RootElement.TryGetProperty("Workflow", out _));
        }

        var promptOnly = WorkflowJson.BuildEnvelope(ApiPrompt, null);
        using (var doc = JsonDocument.Parse(promptOnly))
        {
            Assert.True(doc.RootElement.TryGetProperty("Prompt", out _));
            Assert.False(doc.RootElement.TryGetProperty("Workflow", out _));
        }
    }

    [Fact]
    public void BuildEnvelope_Empty_Throws()
    {
        var ex = Assert.Throws<ServerException>(() => WorkflowJson.BuildEnvelope(null, null));
        Assert.Equal(ErrorCode.WorkflowJsonInvalid, ex.Code);
    }

    [Fact]
    public void ParseIntake_StringWrappedEnvelopeParts()
    {
        var json = $$"""{"Prompt":{{JsonSerializer.Serialize(ApiPrompt)}},"Workflow":{{JsonSerializer.Serialize(UiWorkflow)}}}""";
        var (prompt, workflow) = WorkflowJson.ParseIntake(json);
        Assert.False(string.IsNullOrWhiteSpace(prompt));
        Assert.False(string.IsNullOrWhiteSpace(workflow));
        using var promptDoc = JsonDocument.Parse(prompt!);
        Assert.True(WorkflowJson.IsApiPrompt(promptDoc.RootElement));
        using var workflowDoc = JsonDocument.Parse(workflow!);
        Assert.True(WorkflowJson.IsUiWorkflow(workflowDoc.RootElement));
    }

    [Fact]
    public void ParseIntake_EnvelopeWithExtraProps_TreatedAsGarbage()
    {
        var json = $$"""{"Prompt":{{ApiPrompt}},"extra":1}""";
        var ex = Assert.Throws<ServerException>(() => WorkflowJson.ParseIntake(json));
        Assert.Equal(ErrorCode.WorkflowJsonInvalid, ex.Code);
    }

    [Fact]
    public void ViewModels_HaveNoSourceAssetIdOrAssetId()
    {
        Assert.Null(typeof(WorkflowViewModel).GetProperty("SourceAssetId"));
        Assert.Null(typeof(WorkflowViewModel).GetProperty("AssetId"));
        Assert.Null(typeof(WorkflowShortViewModel).GetProperty("SourceAssetId"));
        Assert.Null(typeof(WorkflowShortViewModel).GetProperty("AssetId"));
    }
}
