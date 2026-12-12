using System.Text.Json.Nodes;
using Aspose.Foss.Cli.TestKit;

namespace Aspose.Foss.Cli.Slides.Tests;

// The engine writes a picture bullet as a:buBlip without a picture, which PowerPoint cannot open, and the CLI has no
// way to give the bullet a picture: so Picture is not offered, while the other bullet types are.
public class WithdrawnMemberTests
{
    [Fact]
    public void A_picture_bullet_is_not_offered_and_setting_it_writes_nothing()
    {
        using var workspace = new Workspace();
        string deck = Deck.MakeStandard(workspace.PathOf("deck.pptx"));
        string paragraph = Deck.At(deck, 0, "Title") + "/paragraph/1";

        JsonObject error = Slides.Refused(deck, workspace.PathOf("out.pptx"), $$$"""
            {"ops": [{"set": "slide/1", "props": {"name": "Renamed"}}, {"set": "{{{paragraph}}}", "props": {"bullet.type": "Picture"}}]}
            """, "OPS_INVALID", 4);

        Assert.Equal(1, (int)error["details"]!["index"]!);
        Assert.Equal("Picture", (string?)error["details"]!["requested"]);
        Assert.Equal(BulletTypes(), Expect.Strings(error["details"]!["available"]));
        string[] offered = BulletTypes();
        Assert.DoesNotContain("Picture", offered);
        Assert.Contains("Symbol", offered);
    }

    private static string[] BulletTypes() => Expect.Strings(Expect.Success(Slides.Run("schema", "slides/ops"))["kinds"]!.AsArray()
        .Single(kind => (string?)kind!["name"] == "paragraph")!["rows"]!.AsArray()
        .Single(row => (string?)row!["name"] == "bullet.type")!["value"]!["enum"]);
}
