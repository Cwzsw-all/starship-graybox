using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>临时诊断脚本：把 TTSDK Build Tool 的公开 API 打到日志，找到可脚本化的打包入口。</summary>
public static class DumpStarkApi
{
    public static void Dump()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!asm.GetName().Name.Contains("ttsdk")) continue;
            sb.AppendLine("== ASSEMBLY " + asm.GetName().Name + " ==");
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
            foreach (var t in types.Where(t => t.IsPublic && (t.Name.Contains("StarkBuilderSettings") || t.Name.Contains("BuildResult") || t.Name.Contains("TTWebGLSettings") || t.Name.Contains("Artifacts"))))
            {
                sb.AppendLine("==== DETAIL " + t.FullName + " ====");
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                    sb.AppendLine("  P " + p.PropertyType.Name + " " + p.Name);
                foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                    sb.AppendLine("  F(" + (f.IsPublic ? "pub" : "priv") + ") " + f.FieldType.Name + " " + f.Name);
                foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    var ps = string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name));
                    sb.AppendLine("  IM " + m.ReturnType.Name + " " + m.Name + "(" + ps + ")");
                }
            }
            foreach (var t in types.Where(t => t.IsPublic))
            {
                sb.AppendLine("TYPE " + t.FullName);
                foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    var ps = string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name));
                    sb.AppendLine("  M " + m.ReturnType.Name + " " + m.Name + "(" + ps + ")");
                }
                foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    sb.AppendLine("  F " + f.FieldType.Name + " " + f.Name);
                }
            }
        }
        var path = Path.Combine(Application.dataPath, "../Reports/ttsdk_api_dump.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, sb.ToString());
        Debug.Log("[DumpStarkApi] written " + path + " lines=" + sb.Length);
    }
}
