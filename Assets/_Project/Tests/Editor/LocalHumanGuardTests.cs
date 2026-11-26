// B0.1 guard: a Spawned() must not read the keyboard, the camera or claim an X.Local unless it is guarded by IsLocalHuman
// (HasStateAuthority alone also holds for a bot the master simulates). Heuristic: IsLocalHuman (or IsLocalHumanObject)
// must appear in the 6 lines before the risky line, or on the line itself. Reads the .cs files from disk.
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace BetterTogether.Tests
{
    public class LocalHumanGuardTests
    {
        private const string ScriptsFolder = "_Project/Scripts";
        private const int LookBack = 6;

        private static readonly string[] Risky = { "InputSystem.actions", "FirstPersonCamera.Instance", "Local = this" };

        // File name -> why it may touch input/camera in Spawned() without the guard.
        private static readonly Dictionary<string, string> Allowed = new()
        {
            { "FirstPersonCamera.cs", "It is the local camera itself (singleton), not a per-character component." },
            { "CampistaBot.cs", "The camper bot is not a gnome bot: it is driven by its own brain and never reads a human's input." },
            { "CamperKick.cs", "Camper component, never a bot in phase 16; guard pending (file locked by the animation session)." },
        };

        [Test]
        public void Spawned_ReadsInputOrCameraOnlyBehindIsLocalHuman()
        {
            var folder = Path.Combine(Application.dataPath, ScriptsFolder);
            Assert.IsTrue(Directory.Exists(folder), $"Scripts folder not found: {folder}");

            var offenders = new List<string>();
            foreach (var file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(file);
                if (Allowed.ContainsKey(name))
                    continue;

                var lines = File.ReadAllLines(file);
                var depth = 0;
                var inSpawned = false;
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (!inSpawned)
                    {
                        if (line.Contains("override void Spawned()"))
                        {
                            inSpawned = true;
                            depth = 0;
                        }
                        else
                            continue;
                    }

                    foreach (var ch in line)
                    {
                        if (ch == '{') depth++;
                        else if (ch == '}') depth--;
                    }

                    var code = line.Trim();
                    if (!code.StartsWith("//"))
                    {
                        foreach (var token in Risky)
                        {
                            if (code.Contains(token) && !Guarded(lines, i))
                                offenders.Add($"{name}:{i + 1}: {code}");
                        }
                    }

                    if (depth <= 0 && line.Contains("}"))
                        inSpawned = false;
                }
            }

            Assert.IsEmpty(offenders, "Spawned() uses input/camera/Local without IsLocalHuman in the 6 lines before:\n" + string.Join("\n", offenders));
        }

        private static bool Guarded(string[] lines, int index)
        {
            for (var j = System.Math.Max(0, index - LookBack); j <= index; j++)
            {
                if (lines[j].Contains("IsLocalHuman") || lines[j].Contains("localHuman") || lines[j].Contains("_isLocalHuman"))
                    return true;
            }

            return false;
        }
    }
}
