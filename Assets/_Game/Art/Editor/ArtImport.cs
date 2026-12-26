using UnityEditor;
using UnityEngine;

namespace PrismPulse.Art.Editor
{
    /// <summary>
    /// Import settings for everything under Art. The FBX files already carry Unity axes (see Tools/Blender/README.md),
    /// so no axis conversion happens here. Materials are kept only as named placeholders:
    /// <c>renderer.sharedMaterials[i].name</c> is the slot name (Frame, Glass, Glow, Mirror, Stone).
    /// </summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        private const string Root = "Assets/_Game/Art/";

        public override uint GetVersion() => 1;

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root + "Models/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = false;
            importer.preserveHierarchy = false;
            importer.sortHierarchyByName = true;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.importConstraints = false;
            importer.addCollider = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
            importer.weldVertices = true;
            importer.keepQuads = false;
            importer.generateSecondaryUV = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "Icon/") && !assetPath.StartsWith(Root + "Hero/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            bool icon = assetPath.StartsWith(Root + "Icon/");
            importer.alphaIsTransparency = !icon;
            importer.textureCompression = icon ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        }
    }
}
