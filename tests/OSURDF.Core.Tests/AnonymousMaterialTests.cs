using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;
using OSURDF.Core.Bundle;
using OSURDF.Core.Model;
using OSURDF.Core.Serialization;
using OSURDF.Core.Urdf;
using Xunit;

namespace OSURDF.Core.Tests;

public sealed class AnonymousMaterialTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "osurdf-material-" + Guid.NewGuid().ToString("N"));
    private readonly string source;

    public AnonymousMaterialTests()
    {
        Directory.CreateDirectory(directory);
        source = Path.Combine(directory, "source.urdf");
        File.WriteAllText(source, """
            <robot name="painted">
              <link name="base">
                <inertial><mass value="1"/><inertia ixx="1" iyy="1" izz="1" ixy="0" ixz="0" iyz="0"/></inertial>
                <visual name="anonymous"><geometry><box size="1 1 1"/></geometry><material name=""><color rgba="0 0 1 0.5"/></material></visual>
                <visual name="named"><geometry><box size="1 1 1"/></geometry><material name="paint"><color rgba="0.2 0.4 0.8 1"/></material></visual>
              </link>
            </robot>
            """);
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "")]
    [InlineData(false, "  ")]
    [InlineData(true, "  ")]
    public void EmptyInlineMaterialNameUsesOneRepresentationAndPreservesColor(bool fromJson, string blankName)
    {
        XDocument xml = XDocument.Load(source);
        xml.Descendants("material").First().SetAttributeValue("name", blankName);
        xml.Save(source);
        RobotDocument model = UrdfCodec.Read(source);
        if (fromJson)
        {
            JObject input = JObject.Parse(RobotJson.Serialize(model));
            input["links"]![0]!["visuals"]![0]!["material"]!["name"] = blankName;
            model = RobotJson.Deserialize(input.ToString());
        }
        Assert.Null(model.Links[0].Visuals[0].Material.Name);
        string bundle = Build(model);
        Assert.True(new RobotBundleVerifier().Verify(bundle).IsValid);
        JObject raw = JObject.Parse(File.ReadAllText(Path.Combine(bundle, "robot.json")));
        Assert.Null(raw["links"]![0]!["visuals"]![0]!["material"]!["name"]);
        var materials = XDocument.Load(Path.Combine(bundle, "robot.urdf")).Descendants("material").ToArray();
        Assert.Equal(2, materials.Length);
        Assert.Null(materials[0].Attribute("name"));
        Assert.Equal("0 0 1 0.5", (string?)materials[0].Element("color")!.Attribute("rgba"));
        Assert.Equal("paint", (string?)materials[1].Attribute("name"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BundleVerifierDetectsRealMaterialNameOrColorChanges(bool changeNamedIdentity)
    {
        string bundle = Build(UrdfCodec.Read(source));
        string urdf = Path.Combine(bundle, "robot.urdf");
        XDocument xml = XDocument.Load(urdf);
        var materials = xml.Descendants("material").ToArray();
        if (changeNamedIdentity)
            materials[1].SetAttributeValue("name", "other-paint");
        else
            materials[0].Element("color")!.SetAttributeValue("rgba", "1 0 0 0.5");
        xml.Save(urdf);
        var result = new RobotBundleVerifier().Verify(bundle);
        Assert.Contains("robot.json and robot.urdf canonical model data do not match.", result.Errors);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InvalidJsonMaterialNameStillFailsTheSchema(bool nullName)
    {
        JObject json = JObject.Parse(RobotJson.Serialize(UrdfCodec.Read(source)));
        json["links"]![0]!["visuals"]![0]!["material"]!["name"] =
            nullName ? JValue.CreateNull() : new JValue(42);
        Assert.Throws<InvalidDataException>(() => RobotJson.Deserialize(json.ToString()));
    }

    [Fact]
    public void TopLevelUrdfMaterialStillRequiresAName()
    {
        XDocument xml = XDocument.Load(source);
        xml.Root!.AddFirst(new XElement("material", new XElement("color", new XAttribute("rgba", "0 0 1 1"))));
        xml.Save(source);
        Assert.Contains("top-level URDF material requires a name", Assert.Throws<InvalidDataException>(() => UrdfCodec.Read(source)).Message);
    }

    private string Build(RobotDocument model) => new RobotBundleBuilder().Build(model, new BundleBuildOptions
    {
        SourceUrdfPath = source,
        OutputDirectory = Path.Combine(directory, "bundle")
    }).OutputDirectory;

    public void Dispose() => Directory.Delete(directory, true);
}
