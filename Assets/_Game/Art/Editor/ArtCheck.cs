using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PrismPulse.Art.Editor
{
    /// <summary>Compares the imported models with what Blender built (Tools/Blender/expected.txt): axes, scale, slots, pivots.</summary>
    public static class ArtCheck
    {
        [MenuItem("Prism Pulse/Check art models")]
        public static void Run()
        {
            var problems = new List<string>();
            int count = 0;
            foreach (string line in File.ReadAllLines("Tools/Blender/expected.txt"))
            {
                if (line.Length == 0) continue;
                string[] part = line.Split('|');
                count++;
                string problem = Compare(part[0], part[1], part[2], part[3].Split(' ').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray());
                if (problem != null) problems.Add(part[0] + "/" + part[1] + ": " + problem);
            }
            foreach (string p in problems) Debug.LogError("ART " + p);
            Debug.Log("ART checked " + count + " meshes, " + problems.Count + " problems");
            if (Application.isBatchMode && problems.Count > 0) EditorApplication.Exit(1);
        }

        private static string Compare(string model, string child, string slots, float[] want)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/" + model + ".fbx");
            if (root == null) return "missing";
            Transform t = model.StartsWith("Monuments") ? root.transform.Find(child) : root.transform;
            if (t == null) return "child missing";
            if (Quaternion.Angle(t.rotation, Quaternion.identity) > 0.01f) return "rotation " + t.eulerAngles;
            if ((t.lossyScale - Vector3.one).magnitude > 1e-4f) return "scale " + t.lossyScale;
            string names = string.Join(",", t.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m == null ? "null" : m.name));
            if (names != slots) return "slots " + names + ", expected " + slots;

            Mesh mesh = t.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = mesh.vertices;
            int[] tri = mesh.triangles;
            Vector3 min = Vector3.one * 1e9f, max = -min;
            foreach (Vector3 p in v) { Vector3 w = t.TransformPoint(p); min = Vector3.Min(min, w); max = Vector3.Max(max, w); }
            if (model == "Pieces/Prism" && !RedIsWest(mesh)) return "exit light colours are missing or on the wrong side";
            float x = 0, z = 0, xz = 0;
            for (int i = 0; i < tri.Length; i += 3)
            {
                Vector3 a = t.TransformPoint(v[tri[i]]), b = t.TransformPoint(v[tri[i + 1]]), c = t.TransformPoint(v[tri[i + 2]]);
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                Vector3 m = (a + b + c) / 3f;
                x += area * m.x; z += area * m.z; xz += area * m.x * m.z;
            }
            float[] got = { min.x, min.y, min.z, max.x, max.y, max.z, x, z, xz };
            for (int i = 0; i < got.Length; i++)
                if (Mathf.Abs(got[i] - want[i]) > 0.002f)
                    return "shape differs, value " + i + " is " + got[i].ToString("F4", CultureInfo.InvariantCulture) + ", expected " + want[i].ToString("F4", CultureInfo.InvariantCulture);
            return null;
        }

        private static bool RedIsWest(Mesh mesh)
        {
            Color[] colors = mesh.colors;
            Vector3[] v = mesh.vertices;
            bool found = false;
            for (int i = 0; i < colors.Length; i++)
            {
                if (colors[i].r < 0.9f || colors[i].g > 0.5f) continue;
                if (v[i].x > -0.2f) return false;
                found = true;
            }
            return found;
        }
    }
}
