using System.Text.Json;
using DevEnv.CommandLib.MCP.Server.Models;

namespace DevEnv.CommandLib.MCP.Server.Tests.Models;

[TestClass]
public sealed class McpModelsTests
{
    [TestMethod]
    public void ToolResultSerializesContentUsingMcpPropertyNames()
    {
        var model = new ToolResult([new ToolContent("text", "operation complete")], IsError: true);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(model));
        var root = json.RootElement;
        root.GetProperty("isError").GetBoolean().Should().BeTrue();
        root.GetProperty("content").GetArrayLength().Should().Be(1);
        root.GetProperty("content")[0].GetProperty("type").GetString().Should().Be("text");
        root.GetProperty("content")[0].GetProperty("text").GetString().Should().Be("operation complete");
    }

    [TestMethod]
    public void ToolInfoSerializesInputSchemaUsingMcpPropertyNames()
    {
        var model = new ToolInfo(
            "sample_tool",
            "Sample tool description.",
            new ToolInputSchema(
                "object",
                new Dictionary<string, ToolProperty>
                {
                    ["solutionPath"] = new("string", "Path to the solution.")
                },
                ["solutionPath"]));

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(model));
        var root = json.RootElement;
        root.GetProperty("name").GetString().Should().Be("sample_tool");
        root.GetProperty("inputSchema").GetProperty("type").GetString().Should().Be("object");
        root.GetProperty("inputSchema").GetProperty("properties").GetProperty("solutionPath").GetProperty("type").GetString().Should().Be("string");
        root.GetProperty("inputSchema").GetProperty("required")[0].GetString().Should().Be("solutionPath");
    }

    [TestMethod]
    public void McpRequestDeserializesProtocolFieldsAndParams()
    {
        const string requestJson = "{\"jsonrpc\":\"2.0\",\"id\":21,\"method\":\"tools/call\",\"params\":{\"name\":\"sample_tool\"}}";

        var request = JsonSerializer.Deserialize<McpRequest>(requestJson);

        request.Should().NotBeNull();
        request!.JsonRpc.Should().Be("2.0");
        request.Method.Should().Be("tools/call");
        ((JsonElement)request.Id!).GetInt32().Should().Be(21);
        ((JsonElement)request.Params!).GetProperty("name").GetString().Should().Be("sample_tool");
    }
}
