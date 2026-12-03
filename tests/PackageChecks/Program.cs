using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

const string toolboxId = "b1f37dd5-7731-4c5c-b48b-52e9b6a7c238";
const string toolbarAsset = "Schrodinger.rui";
const string pluginAsset = "Schrodinger.rhp";
string[] buttonCommands = { "LocalAssemblyClearance", "RailTweenCurves", "QuickCPlane" };

using ZipArchive zip = ZipFile.OpenRead(args.Single());
string[] runtimeFiles = { pluginAsset, toolbarAsset, "manifest.yml",
    "Schrodinger.deps.json", "Schrodinger.runtimeconfig.json" };
Check(new HashSet<string>(runtimeFiles).SetEquals(zip.Entries.Select(entry => entry.FullName)) &&
    zip.Entries.Count == runtimeFiles.Length, "Wrong package entries or unexpected additional plug-in/dependency.");

using var assembly = new MemoryStream();
using (Stream stream = zip.GetEntry(pluginAsset)!.Open())
    stream.CopyTo(assembly);
assembly.Position = 0;
using var pe = new PEReader(assembly);
MetadataReader metadata = pe.GetMetadataReader();
AssemblyDefinition definition = metadata.GetAssemblyDefinition();
Check(metadata.GetString(definition.Name) == "Schrodinger", "Unexpected plug-in assembly name.");
Check(ReadAssemblyGuid(metadata, definition) == toolboxId, "Toolbox plug-in ID differs.");
var commands = new HashSet<string>(StringComparer.Ordinal);
int plugins = 0;
foreach (TypeDefinitionHandle handle in metadata.TypeDefinitions)
{
    TypeDefinition type = metadata.GetTypeDefinition(handle);
    if ((type.Attributes & TypeAttributes.VisibilityMask) != TypeAttributes.Public ||
        (type.Attributes & TypeAttributes.Abstract) != 0 ||
        type.BaseType.Kind != HandleKind.TypeReference)
        continue;

    var baseType = metadata.GetTypeReference((TypeReferenceHandle)type.BaseType);
    string baseName = metadata.GetString(baseType.Namespace) + "." + metadata.GetString(baseType.Name);
    if (baseName == "Rhino.PlugIns.PlugIn")
        plugins++;

    if (baseName != "Rhino.Commands.Command")
        continue;
    MethodDefinition name = type.GetMethods().Select(metadata.GetMethodDefinition)
        .Single(method => metadata.GetString(method.Name) == "get_EnglishName");
    byte[] il = pe.GetMethodBody(name.RelativeVirtualAddress).GetILBytes()!;
    Check(il.Length == 6 && il[0] == 0x72 && il[5] == 0x2A, "Expected a literal command name.");
    int token = BinaryPrimitives.ReadInt32LittleEndian(il.AsSpan(1, 4));
    Check((token & unchecked((int)0xFF000000)) == 0x70000000, "Expected a user-string command name.");
    string commandName = metadata.GetUserString(MetadataTokens.UserStringHandle(token & 0x00FFFFFF));
    Check(commands.Add(commandName), $"Duplicate command {commandName}.");
}
Check(plugins == 1 && commands.SetEquals(buttonCommands.Append("LocalAssemblyClearanceSelfTest")),
    "Expected one plug-in, three feature commands and one QA command.");

using Stream ruiStream = zip.GetEntry(toolbarAsset)!.Open();
XElement rui = XDocument.Load(ruiStream).Root!;
Check(rui.Name == "RhinoUI" && (string?)rui.Attribute("plug_in_guid") == toolboxId,
    "The RUI does not declare the unified plug-in ID.");
var toolbar = rui.Element("tool_bars")!.Elements("tool_bar").Single();
Check((string?)toolbar.Element("text")?.Element("locale_1033") == "Mspd", "Unexpected toolbar name.");
var group = rui.Element("tool_bar_groups")!.Elements("tool_bar_group").Single();
Check((string?)group.Element("tool_bar_group_item")?.Element("tool_bar_id") == (string?)toolbar.Attribute("guid"),
    "The toolbar group does not reference Mspd.");
var elementsWithIds = rui.DescendantsAndSelf().Attributes("guid").Select(attribute => Guid.Parse(attribute.Value)).ToArray();
Check(elementsWithIds.Length == elementsWithIds.Distinct().Count(), "Duplicated IDs in the RUI.");

var macros = rui.Element("macros")!.Elements("macro_item").ToDictionary(item => (string)item.Attribute("guid")!);
var icons = rui.Element("icons")!.Elements("icon").ToDictionary(item => (string)item.Attribute("guid")!);
var buttonItems = toolbar.Elements("tool_bar_item").ToArray();
Check(buttonItems.Length == buttonCommands.Length, "Unexpected toolbar button count.");
for (int i = 0; i < buttonItems.Length; i++)
{
    string command = buttonCommands[i];
    XElement button = buttonItems[i];
    XElement macro = macros[button.Element("left_macro_id")!.Value];
    Check((string?)macro.Element("script") == "! _" + command, $"Wrong button macro for {command}.");
    Check(commands.Contains(command), $"Missing implementation for {command}.");
    XElement icon = icons[(string)macro.Attribute("bitmap_id")!];
    foreach (string theme in new[] { "light", "dark" })
    {
        XElement svg = icon.Element(theme)!.Elements(XName.Get("svg", "http://www.w3.org/2000/svg")).Single();
        Check((string?)svg.Attribute("viewBox") == "0 0 48 48" && svg.Descendants().Any(), $"Missing {theme} icon for {command}.");
    }
    Console.WriteLine($"PASS: Mspd button -> {command} -> compiled Rhino command (light and dark icon).");
}

using var manifest = new StreamReader(zip.GetEntry("manifest.yml")!.Open());
string yaml = manifest.ReadToEnd();
Check(yaml.Contains("name: schrodinger\n", StringComparison.Ordinal) &&
    yaml.Contains("version: 0.1.0-preview.1\n", StringComparison.Ordinal), "Unexpected package name or version.");
Console.WriteLine("PASS: .yak structure, one plug-in ID and all four compiled commands.");

static string ReadAssemblyGuid(MetadataReader metadata, AssemblyDefinition assembly)
{
    foreach (CustomAttributeHandle handle in assembly.GetCustomAttributes())
    {
        CustomAttribute attribute = metadata.GetCustomAttribute(handle);
        if (attribute.Constructor.Kind != HandleKind.MemberReference)
            continue;
        var constructor = metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
        if (constructor.Parent.Kind != HandleKind.TypeReference)
            continue;
        var type = metadata.GetTypeReference((TypeReferenceHandle)constructor.Parent);
        if (metadata.GetString(type.Namespace) != "System.Runtime.InteropServices" ||
            metadata.GetString(type.Name) != "GuidAttribute")
            continue;
        BlobReader data = metadata.GetBlobReader(attribute.Value);
        Check(data.ReadUInt16() == 1, "Invalid assembly GUID attribute.");
        return data.ReadSerializedString() ?? throw new InvalidOperationException("Missing GUID value.");
    }
    throw new InvalidOperationException("Missing assembly GUID.");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
