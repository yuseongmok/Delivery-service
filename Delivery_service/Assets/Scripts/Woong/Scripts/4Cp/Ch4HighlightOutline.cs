using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 전용 URP 호환 두꺼운 붉은 아웃라인 컴포넌트 (4Cp 독립 구현).
    /// - 로우폴리(플랫 셰이딩) 캐릭터의 깨진 노멀에서도 틈이 생기지 않도록
    ///   동일 위치 정점의 노멀을 평균화(Smooth Normal)해 외곽으로 확장한 Inverted-Hull 메쉬를 생성한다.
    /// - SkinnedMeshRenderer의 bones/rootBone을 그대로 공유해 애니메이션/IK 자세를 실시간으로 따라간다.
    /// </summary>
    public sealed class Ch4HighlightOutline : MonoBehaviour
    {
        private readonly List<GameObject> outlineObjects = new List<GameObject>();
        private readonly List<Mesh> generatedMeshes = new List<Mesh>();
        private Material outlineMaterial;
        private bool built;

        public static void SetOutline(GameObject target, bool enabled, Color color, float worldThickness = 0.028f)
        {
            if (target == null) return;
            var comp = target.GetComponent<Ch4HighlightOutline>();
            if (!enabled)
            {
                if (comp != null) comp.SetVisible(false);
                return;
            }

            if (comp == null) comp = target.AddComponent<Ch4HighlightOutline>();
            comp.Apply(color, worldThickness);
        }

        public void Apply(Color color, float worldThickness)
        {
            if (!built)
            {
                BuildHullObjects(color, worldThickness);
                built = outlineObjects.Count > 0;
            }
            else if (outlineMaterial != null)
            {
                SetMaterialColor(outlineMaterial, color);
            }

            SetVisible(true);
        }

        public void SetVisible(bool visible)
        {
            for (int i = 0; i < outlineObjects.Count; i++)
            {
                if (outlineObjects[i] != null) outlineObjects[i].SetActive(visible);
            }
        }

        private void BuildHullObjects(Color color, float worldThickness)
        {
            ClearHullObjects();

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Unlit/Color")
                            ?? Shader.Find("Sprites/Default");
            outlineMaterial = new Material(shader);
            outlineMaterial.name = "Ch4_RedOutlineMat";
            SetMaterialColor(outlineMaterial, color);

            // URP Unlit / Standard Unlit: _Cull = 1 (Front face culling -> 뒷면 외곽 실루엣만 렌더)
            if (outlineMaterial.HasProperty("_Cull")) outlineMaterial.SetFloat("_Cull", (float)CullMode.Front);
            if (outlineMaterial.HasProperty("_Surface")) outlineMaterial.SetFloat("_Surface", 0f);
            if (outlineMaterial.HasProperty("_ZWrite")) outlineMaterial.SetFloat("_ZWrite", 1f);
            outlineMaterial.renderQueue = (int)RenderQueue.Geometry + 20;

            // 반드시 현재 씬에서 활성화된 실제 캐릭터 메쉬만 대상으로 아웃라인을 생성한다.
            // (프리팹 내부에 비활성화된 다른 캐릭터 파츠·더플백·치마·긴머리 등이 붉게 겹치는 현상 방지)
            var skinnedList = GetComponentsInChildren<SkinnedMeshRenderer>(false);
            for (int i = 0; i < skinnedList.Length; i++)
            {
                var src = skinnedList[i];
                if (src == null || !src.enabled || !src.gameObject.activeInHierarchy || src.sharedMesh == null) continue;
                if (src.name.StartsWith("Ch4_OutlineHull")) continue;
                if (IsWeaponOrEffectTransform(src.transform)) continue;

                float meshToWorld = EstimateMeshToWorldScale(src.bounds, src.sharedMesh.bounds, src.transform.lossyScale);
                float localExtrude = worldThickness / Mathf.Max(0.0005f, meshToWorld);

                Mesh hullMesh = src.sharedMesh.isReadable
                    ? BuildExtrudedSmoothMesh(src.sharedMesh, localExtrude)
                    : null;
                bool usedScaledFallback = hullMesh == null;
                if (hullMesh != null) generatedMeshes.Add(hullMesh);

                var hullGo = new GameObject("Ch4_OutlineHull_" + src.name);
                hullGo.transform.SetParent(src.transform.parent, false);
                hullGo.transform.localPosition = src.transform.localPosition;
                hullGo.transform.localRotation = src.transform.localRotation;
                hullGo.transform.localScale = usedScaledFallback ? src.transform.localScale * 1.032f : src.transform.localScale;
                hullGo.layer = 2; // Ignore Raycast

                var hullSmr = hullGo.AddComponent<SkinnedMeshRenderer>();
                hullSmr.sharedMesh = usedScaledFallback ? src.sharedMesh : hullMesh;
                hullSmr.bones = src.bones;
                hullSmr.rootBone = src.rootBone;
                hullSmr.updateWhenOffscreen = true;
                hullSmr.shadowCastingMode = ShadowCastingMode.Off;
                hullSmr.receiveShadows = false;
                hullSmr.sharedMaterials = BuildMaterialArray(hullSmr.sharedMesh.subMeshCount, outlineMaterial);

                outlineObjects.Add(hullGo);
            }

            var meshFilters = GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || !mf.gameObject.activeInHierarchy || mf.sharedMesh == null) continue;
                if (mf.name.StartsWith("Ch4_OutlineHull")) continue;
                if (IsWeaponOrEffectTransform(mf.transform)) continue;

                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;

                float meshToWorld = EstimateMeshToWorldScale(mr.bounds, mf.sharedMesh.bounds, mf.transform.lossyScale);
                float localExtrude = worldThickness / Mathf.Max(0.0005f, meshToWorld);

                Mesh hullMesh = mf.sharedMesh.isReadable
                    ? BuildExtrudedSmoothMesh(mf.sharedMesh, localExtrude)
                    : null;
                bool usedScaledFallback = hullMesh == null;
                if (hullMesh != null) generatedMeshes.Add(hullMesh);

                var hullGo = new GameObject("Ch4_OutlineHull_" + mf.name);
                hullGo.transform.SetParent(mf.transform, false);
                hullGo.transform.localPosition = Vector3.zero;
                hullGo.transform.localRotation = Quaternion.identity;
                hullGo.transform.localScale = usedScaledFallback ? Vector3.one * 1.042f : Vector3.one;
                hullGo.layer = 2; // Ignore Raycast

                var hullMf = hullGo.AddComponent<MeshFilter>();
                hullMf.sharedMesh = usedScaledFallback ? mf.sharedMesh : hullMesh;
                var hullMr = hullGo.AddComponent<MeshRenderer>();
                hullMr.shadowCastingMode = ShadowCastingMode.Off;
                hullMr.receiveShadows = false;
                hullMr.sharedMaterials = BuildMaterialArray(hullMf.sharedMesh.subMeshCount, outlineMaterial);

                outlineObjects.Add(hullGo);
            }
        }

        private bool IsWeaponOrEffectTransform(Transform t)
        {
            Transform cur = t;
            while (cur != null && cur != transform)
            {
                if (cur.name.StartsWith("Ch4Weapon_") || cur.name.StartsWith("Ch4SniperLaser") || cur.name.StartsWith("BossBat") || cur.name.StartsWith("BossPistol"))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private static float EstimateMeshToWorldScale(Bounds worldBounds, Bounds meshBounds, Vector3 lossyScale)
        {
            if (meshBounds.size.y > 0.0001f && worldBounds.size.y > 0.001f)
            {
                return worldBounds.size.y / meshBounds.size.y;
            }
            return Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Max(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
        }

        private static Material[] BuildMaterialArray(int subMeshCount, Material mat)
        {
            int count = Mathf.Max(1, subMeshCount);
            var mats = new Material[count];
            for (int i = 0; i < count; i++) mats[i] = mat;
            return mats;
        }

        private static void SetMaterialColor(Material mat, Color color)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        private static Mesh BuildExtrudedSmoothMesh(Mesh source, float extrudeDistance)
        {
            if (source == null || source.vertexCount == 0) return null;

            Mesh copy = Instantiate(source);
            copy.name = source.name + "_Ch4Outline";

            Vector3[] verts = copy.vertices;
            Vector3[] normals = copy.normals;
            if (normals == null || normals.Length != verts.Length)
            {
                copy.RecalculateNormals();
                normals = copy.normals;
            }

            // 동일 좌표 정점들의 노멀을 합산·정규화해 로우폴리 하드 엣지에서도 틈 없는 실루엣 확장
            var accum = new Dictionary<Vector3Int, Vector3>(verts.Length);
            const float quant = 10000f;

            for (int i = 0; i < verts.Length; i++)
            {
                var key = new Vector3Int(
                    Mathf.RoundToInt(verts[i].x * quant),
                    Mathf.RoundToInt(verts[i].y * quant),
                    Mathf.RoundToInt(verts[i].z * quant));

                if (accum.TryGetValue(key, out Vector3 sum))
                    accum[key] = sum + normals[i];
                else
                    accum[key] = normals[i];
            }

            for (int i = 0; i < verts.Length; i++)
            {
                var key = new Vector3Int(
                    Mathf.RoundToInt(verts[i].x * quant),
                    Mathf.RoundToInt(verts[i].y * quant),
                    Mathf.RoundToInt(verts[i].z * quant));

                Vector3 smoothNormal = accum[key];
                if (smoothNormal.sqrMagnitude > 0.00001f) smoothNormal.Normalize();
                else smoothNormal = normals[i];

                verts[i] += smoothNormal * extrudeDistance;
            }

            copy.vertices = verts;
            copy.RecalculateBounds();
            return copy;
        }

        private void ClearHullObjects()
        {
            for (int i = 0; i < outlineObjects.Count; i++)
            {
                if (outlineObjects[i] != null) Destroy(outlineObjects[i]);
            }
            outlineObjects.Clear();

            for (int i = 0; i < generatedMeshes.Count; i++)
            {
                if (generatedMeshes[i] != null) Destroy(generatedMeshes[i]);
            }
            generatedMeshes.Clear();

            if (outlineMaterial != null)
            {
                Destroy(outlineMaterial);
                outlineMaterial = null;
            }
            built = false;
        }

        private void OnDestroy()
        {
            ClearHullObjects();
        }
    }
}
