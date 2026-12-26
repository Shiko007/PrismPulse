using UnityEngine;
using UnityEngine.Rendering;

namespace PrismPulse.Board
{
    /// <summary>
    /// A small texture of the board seen from above: light falling on it and the shade under pieces. Every board
    /// shader reads it, which lets slate, metal and glass pick up coloured light without any real lights.
    /// </summary>
    internal sealed class LightPool
    {
        private const int TexelsPerCell = 14;
        private const int MaxWidth = 11, MaxHeight = 13; // 9 x 11 cells and a margin of one
        private static readonly int TexId = Shader.PropertyToID("_BoardLightTex"), RectId = Shader.PropertyToID("_BoardLightRect");

        private readonly CommandBuffer _commands = new CommandBuffer { name = "Board light" };
        private readonly RenderTexture _texture;

        public LightPool()
        {
            _texture = new RenderTexture(MaxWidth * TexelsPerCell, MaxHeight * TexelsPerCell, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "Board light", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
        }

        public void Prepare(int width, int height)
        {
            var min = new Vector2(-width * 0.5f - 1, -height * 0.5f - 1);
            Shader.SetGlobalVector(RectId, new Vector4(min.x, min.y, 1f / Mathf.Max(MaxWidth, width + 2), 1f / Mathf.Max(MaxHeight, height + 2)));
            Shader.SetGlobalTexture(TexId, _texture);
        }

        public void Draw(Mesh beams, Material beamMaterial, Mesh fx, Material fxMaterial)
        {
            _commands.Clear();
            _commands.SetRenderTarget(_texture, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            _commands.ClearRenderTarget(false, true, Color.clear);
            _commands.DrawMesh(beams, Matrix4x4.identity, beamMaterial, 0, 1);
            _commands.DrawMesh(fx, Matrix4x4.identity, fxMaterial, 0, 1);
            Graphics.ExecuteCommandBuffer(_commands);
        }

        /// <summary>iOS may drop render textures while the app is in the background.</summary>
        public bool Lost => !_texture.IsCreated();

        public void Destroy()
        {
            _commands.Release();
            Object.DestroyImmediate(_texture);
        }
    }
}
