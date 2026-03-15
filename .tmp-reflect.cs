using System;
using System.IO;
using System.Linq;
using System.Reflection;
var dll = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages", "nettopologysuite", "2.6.0", "lib", "netstandard2.0", "NetTopologySuite.dll");
var asm = Assembly.LoadFrom(dll);
foreach (var t in asm.GetTypes().Where(t => t.Namespace != null && t.Namespace.Contains("Triangulate")).OrderBy(t => t.FullName))
{
    Console.WriteLine(t.FullName);
}
