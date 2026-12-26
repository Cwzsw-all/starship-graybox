using System;
using System.IO;
using UnityEditor;

/// <summary>
/// 舰船模型导入预设：只作用于 Assets/Art/Ships 下的模型。
/// 米制缩放 1.0、关闭网格压缩与 Read/Write、生成切线、开启网格优化，避免逐个人工设置导致比例或性能偏差。
/// </summary>
class ShipAssetImportPostprocessor : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Art/Ships/", StringComparison.Ordinal)) return;

        var importer = (ModelImporter)assetImporter;
        importer.globalScale = 1f;
        importer.meshCompression = ModelImporterMeshCompression.Off;
        importer.isReadable = false;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        importer.optimizeMeshPolygons = true;
        importer.optimizeMeshVertices = true;
    }
}
