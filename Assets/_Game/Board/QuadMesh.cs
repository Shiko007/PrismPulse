using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace PrismPulse.Board
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct QuadVertex
    {
        public Vector3 Position;
        public Vector4 Color, A, B; // vertex attribute order is fixed by the engine
    }

    /// <summary>A mesh of quads that is refilled without allocating. All four corners share data; A.xy is the corner.</summary>
    internal sealed class QuadMesh
    {
        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        private readonly QuadVertex[] _vertices;
        private readonly int _capacity;
        private int _count;
        public readonly Mesh Mesh;

        public QuadMesh(string name, int capacity)
        {
            _capacity = capacity;
            _vertices = new QuadVertex[capacity * 4];
            Mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            Mesh.MarkDynamic();
            Mesh.SetVertexBufferParams(capacity * 4,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
            var indices = new ushort[capacity * 6];
            for (int q = 0, i = 0; q < capacity; q++)
            {
                int v = q * 4;
                indices[i++] = (ushort)v; indices[i++] = (ushort)(v + 1); indices[i++] = (ushort)(v + 2);
                indices[i++] = (ushort)v; indices[i++] = (ushort)(v + 2); indices[i++] = (ushort)(v + 3);
            }
            Mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            Mesh.SetIndexBufferData(indices, 0, 0, indices.Length, Quiet);
            Mesh.subMeshCount = 1;
            Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 60);
            End();
        }

        public int Count => _count;
        public void Begin() => _count = 0;

        /// <summary>Corner x runs from <paramref name="x0"/> to 1, corner y from -1 to 1.</summary>
        public void Add(Vector3 position, float x0, Vector2 size, Vector4 b, Vector4 color)
        {
            if (_count == _capacity) return;
            int v = _count++ * 4;
            Set(v, position, new Vector4(x0, -1, size.x, size.y), b, color);
            Set(v + 1, position, new Vector4(x0, 1, size.x, size.y), b, color);
            Set(v + 2, position, new Vector4(1, 1, size.x, size.y), b, color);
            Set(v + 3, position, new Vector4(1, -1, size.x, size.y), b, color);
        }

        private void Set(int v, Vector3 position, Vector4 a, Vector4 b, Vector4 color)
        {
            ref var q = ref _vertices[v];
            q.Position = position;
            q.A = a;
            q.B = b;
            q.Color = color;
        }

        public void End()
        {
            if (_count > 0) Mesh.SetVertexBufferData(_vertices, 0, 0, _count * 4, 0, Quiet);
            Mesh.SetSubMesh(0, new SubMeshDescriptor(0, _count * 6), Quiet);
        }

        public void Destroy() => Object.DestroyImmediate(Mesh);
    }
}
