using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

internal static partial class RegressionTests
{
    // Use real metadata so 1.6 can be inspected without loading its .NET Framework DLL into .NET 10.
    private static void CheckPackages(string package)
    {
        foreach (var version in new[] { "1.6", "1.7" })
        {
            string root = Path.Combine(package, version);
            string file = Path.Combine(root, "Assemblies", "Rucksacks.dll");
            using var stream = File.OpenRead(file);
            using var pe = new PEReader(stream);
            MetadataReader reader = pe.GetMetadataReader();
            Check(reader.GetString(reader.GetAssemblyDefinition().Name) == "Rucksacks",
                $"{version} must contain the Rucksacks assembly.");
            var classes = reader.TypeDefinitions.Select(handle => reader.GetTypeDefinition(handle))
                .Select(t => reader.GetString(t.Namespace) + "." + reader.GetString(t.Name))
                .ToHashSet(StringComparer.Ordinal);

            // Include Class attributes and element values such as thingClass, driverClass and workerClass.
            var referenced = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var category in new[] { "Defs", "Patches" })
            foreach (string xml in Directory.EnumerateFiles(Path.Combine(root, category), "*.xml", SearchOption.AllDirectories))
            foreach (var node in XDocument.Load(xml).Descendants())
            {
                var value = node.Attribute("Class")?.Value;
                if (value?.StartsWith("Rucksacks.", StringComparison.Ordinal) == true)
                    referenced.Add(value.Trim());
                if (!node.HasElements && node.Value.Trim().StartsWith("Rucksacks.", StringComparison.Ordinal))
                    referenced.Add(node.Value.Trim());
            }

            Check(referenced.Contains("Rucksacks.StatPart_RucksackMountedWeaponValue"),
                $"{version} is missing the mounted gun market value patch.");
            foreach (string name in referenced)
                Check(classes.Contains(name), $"{version} XML references {name} but it is missing from {file}. Rebuild both versions.");

            Console.WriteLine($"{version}: all {referenced.Count} Rucksacks classes referenced in XML are present.");
        }
    }
}
