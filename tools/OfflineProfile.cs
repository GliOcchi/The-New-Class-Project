// Test-only BepInEx preloader. Redirect both paths before the game's first
// JIT compilation. Never write the modified assembly back to the filesystem.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

public static class OfflineProfile
{
    public static IEnumerable<string> TargetDLLs { get { yield return "Assembly-CSharp.dll"; } }

    public static void Patch(AssemblyDefinition assembly)
    {
        var root = Environment.CurrentDirectory;
        if (!Environment.GetCommandLineArgs().Contains("-tncp-isolated-check") ||
            !File.Exists(Path.Combine(root, "tncp-test.txt"))) return;
        Redirect(assembly, "ModManager", "ModConfigurationPath", Path.Combine(root, "test-modconfig.json"));
        Redirect(assembly, "SaveLoadUtils", "SaveGamePath", Path.Combine(root, "test-saves"));
    }

    static void Redirect(AssemblyDefinition assembly, string type, string property, string path)
    {
        var getter = assembly.MainModule.Types.Single(t => t.Name == type)
            .Properties.Single(p => p.Name == property).GetMethod;
        getter.Body = new MethodBody(getter);
        var il = getter.Body.GetILProcessor();
        il.Emit(OpCodes.Ldstr, path);
        il.Emit(OpCodes.Ret);
    }
}
