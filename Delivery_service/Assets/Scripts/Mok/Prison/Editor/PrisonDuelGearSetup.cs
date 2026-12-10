#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeliveryService.Mok.Editor
{
    /// <summary>
    /// PrisonChapter 씬에 김정민 파란 완장 위치 보정, 플레이어·김정민 로우폴리 복싱 글러브 에셋 적용,
    /// 그리고 소매치기 난이도 완화 직렬화 값을 백업 후 안전하게 반영·저장한다.
    /// </summary>
    [InitializeOnLoad]
    public static class PrisonDuelGearSetup
    {
        const string Folder = "Assets/DeliveryPrisonChapter/MedicineMission";
        const string TriggerPath = "Temp/PrisonDuelGearSetup";

        static PrisonDuelGearSetup()
        {
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying || EditorApplication.isCompiling || !File.Exists(TriggerPath))
                return;

            var activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || activeScene.name != "PrisonChapter")
                return;

            File.Delete(TriggerPath);
            try
            {
                ApplyToActivePrisonScene();
            }
            catch (Exception ex)
            {
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/Prison-duel-gear-setup.txt", ex.ToString());
                Debug.LogException(ex);
            }
        }

        [MenuItem("Tools/Prison/Apply Armband, Gloves & Pickpocket Tuning")]
        public static void ApplyMenu()
        {
            ApplyToActivePrisonScene();
        }

        public static void ApplyToActivePrisonScene()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                Debug.LogWarning("[PrisonDuelGearSetup] Play 모드를 종료한 뒤(Edit Mode에서) 실행하세요.");
                return;
            }

            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "PrisonChapter")
                throw new Exception("PrisonChapter 씬을 연 상태에서 실행하세요.");

            Directory.CreateDirectory("Logs");
            string backupPath = $"Logs/Prison-before-duel-gear-{DateTime.Now:yyyyMMdd-HHmmss}.unity";
            if (!EditorSceneManager.SaveScene(scene, backupPath, true))
                throw new Exception("씬 백업 저장에 실패했습니다: " + backupPath);

            Directory.CreateDirectory(Folder);

            Mesh leftMesh = SaveOrReplaceMeshAsset(Folder + "/복싱 글러브 왼손.asset", PrisonDuelGear.BuildBoxingGloveMesh(true));
            Mesh rightMesh = SaveOrReplaceMeshAsset(Folder + "/복싱 글러브 오른손.asset", PrisonDuelGear.BuildBoxingGloveMesh(false));
            Material playerMat = SaveOrUpdateMaterialAsset(Folder + "/플레이어 복싱 글러브.mat", new Color(0.74f, 0.14f, 0.12f, 1f), 0.28f);
            Material bossMat = SaveOrUpdateMaterialAsset(Folder + "/김정민 복싱 글러브.mat", new Color(0.11f, 0.28f, 0.62f, 1f), 0.26f);
            Material strapMat = SaveOrUpdateMaterialAsset(Folder + "/복싱 글러브 스트랩.mat", new Color(0.92f, 0.89f, 0.82f, 1f), 0.16f);

            var duel = Object.FindFirstObjectByType<PrisonMedicineDuel>(FindObjectsInactive.Include);
            string armbandInfo = "not-found";
            if (duel && duel.presentation)
            {
                var band = PrisonDuelGear.AlignBlueArmband(duel.boss, duel.presentation.bossAnimator);
                if (band)
                {
                    EditorUtility.SetDirty(band);
                    armbandInfo = $"{band.name} localPos={band.localPosition} localScale={band.localScale}";
                }

                PrisonDuelGear.EnsureBossGloves(duel.presentation.bossAnimator, true, leftMesh, rightMesh, bossMat, strapMat);
                PrisonDuelGear.EnsurePlayerGloves(duel.presentation.playerHands, true, leftMesh, rightMesh, playerMat, strapMat);
                EditorUtility.SetDirty(duel.boss);
                if (duel.presentation.playerHands) EditorUtility.SetDirty(duel.presentation.playerHands);
            }

            var pickpocket = Object.FindFirstObjectByType<PrisonPickpocket>(FindObjectsInactive.Include);
            if (pickpocket)
            {
                pickpocket.pullDistance = 440f;
                pickpocket.noisySpeed = 360f;
                pickpocket.noiseRecovery = 0.72f;
                pickpocket.snagDistance = 42f;
                pickpocket.catchSeconds = 2.15f;
                pickpocket.stirInterval = new Vector2(3.2f, 4.6f);
                pickpocket.stirDuration = 0.85f;
                pickpocket.reactionGrace = 0.52f;
                EditorUtility.SetDirty(pickpocket);
            }

            var keysMission = Object.FindFirstObjectByType<PrisonKeysMission>(FindObjectsInactive.Include);
            if (keysMission)
            {
                keysMission.approachNoticeSeconds = 1.45f;
                keysMission.closeApproachNoticeSeconds = 1.0f;
                EditorUtility.SetDirty(keysMission);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            string summary =
                $"PASS backup={backupPath}\n" +
                $"armband={armbandInfo}\n" +
                $"bossGloves={(duel && duel.presentation && duel.presentation.bossAnimator ? "saved" : "missing")}\n" +
                $"playerGloves={(duel && duel.presentation && duel.presentation.playerHands ? "saved" : "missing")}\n" +
                $"pickpocket={(pickpocket ? $"pull={pickpocket.pullDistance} speed={pickpocket.noisySpeed} grace={pickpocket.reactionGrace}" : "missing")}";
            File.WriteAllText("Logs/Prison-duel-gear-setup.txt", summary);
            Debug.Log("[PrisonDuelGearSetup] " + summary.Replace("\n", " | "));
        }

        static Mesh SaveOrReplaceMeshAsset(string path, Mesh generated)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                existing.Clear();
                existing.subMeshCount = generated.subMeshCount;
                existing.SetVertices(generated.vertices);
                for (int s = 0; s < generated.subMeshCount; s++)
                {
                    existing.SetTriangles(generated.GetTriangles(s), s);
                }
                existing.RecalculateNormals();
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(generated);
                return existing;
            }
            AssetDatabase.CreateAsset(generated, path);
            return generated;
        }

        static Material SaveOrUpdateMaterialAsset(string path, Color color, float smoothness)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing)
            {
                if (existing.HasProperty("_BaseColor")) existing.SetColor("_BaseColor", color);
                if (existing.HasProperty("_Color")) existing.SetColor("_Color", color);
                if (existing.HasProperty("_Smoothness")) existing.SetFloat("_Smoothness", smoothness);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            var mat = PrisonDuelGear.CreateGloveMaterial(color, smoothness, Path.GetFileNameWithoutExtension(path));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
#endif
