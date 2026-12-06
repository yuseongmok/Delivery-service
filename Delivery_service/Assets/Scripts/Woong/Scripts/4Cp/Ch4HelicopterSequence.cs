using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DeliveryService.Mok;
using UnityEngine;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 스폰된 헬기 오브젝트에 직접 부착되어 메인 프로펠러와 보조(꼬리) 프로펠러를
    /// 매 프레임 정확한 로컬 회전축으로 부드럽게 회전시키는 전용 컴포넌트.
    /// </summary>
    public sealed class Ch4HeliRotorSpinner : MonoBehaviour
    {
        public Transform mainRotor;
        public Vector3 mainSpinAxis = Vector3.up;
        public Transform tailRotor;
        public Vector3 tailSpinAxis = Vector3.right;

        public float mainRotorRpmDegrees = 1280f;
        public float tailRotorRpmDegrees = 2150f;
        public float speedMultiplier = 1f;
        public bool spinning = true;

        private void Update()
        {
            if (!spinning || Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            if (mainRotor != null)
            {
                mainRotor.Rotate(mainSpinAxis, mainRotorRpmDegrees * speedMultiplier * dt, Space.Self);
            }
            if (tailRotor != null)
            {
                tailRotor.Rotate(tailSpinAxis, tailRotorRpmDegrees * speedMultiplier * dt, Space.Self);
            }
        }
    }

    /// <summary>
    /// 챕터 4 헬리콥터 연출 전용 컴포넌트.
    /// - 연출 3: 박진웅이 탑승한 헬리콥터의 이륙 및 저 멀리 하늘 끝으로 천천히 계속 날아가는 연속 이탈 비행.
    /// - 연출 4: 아군 헬리콥터의 착륙 구역 하강 → 탑승 후 플레이어 최초 스폰 방향 하늘로의 이륙/추격 비행.
    /// - YoutHeli.prefab을 비롯한 임의의 헬기 프리팹에서 메인·보조(꼬리) 프로펠러와 정확한 회전축을 자동 탐색해 회전시킨다.
    /// </summary>
    public sealed class Ch4HelicopterSequence : MonoBehaviour
    {
        [Header("로터 회전 속도")]
        public float mainRotorRpmDegrees = 1280f;
        public float tailRotorRpmDegrees = 2150f;

        [Header("박진웅 탈출 헬기 원거리 비행 설정")]
        [Tooltip("이륙 후 저 멀리 천천히 날아가는 순항 수평 속도 (m/s)")]
        [Min(4f)] public float parkEscapeCruiseSpeed = 16.5f;
        [Tooltip("이륙 후 순항 중 완만하게 상승하는 수직 속도 (m/s)")]
        [Min(0.5f)] public float parkEscapeClimbSpeed = 2.6f;

        private Ch4HeliRotorSpinner activeSpinner;
        private AudioSource rotorAudio;

        public GameObject SpawnOrBindHelicopter(GameObject prefabOrSceneObj, Vector3 position, Quaternion rotation, string fallbackName)
        {
            GameObject heliObj;
            if (prefabOrSceneObj != null)
            {
                if (prefabOrSceneObj.scene.IsValid())
                {
                    heliObj = prefabOrSceneObj;
                    heliObj.SetActive(true);
                    heliObj.transform.SetPositionAndRotation(position, rotation);
                }
                else
                {
                    heliObj = Instantiate(prefabOrSceneObj, position, rotation);
                    heliObj.name = fallbackName;
                }
            }
            else
            {
                heliObj = CreateFallbackHelicopter(position, rotation, fallbackName);
            }

            // 전투용 헬기 스크립트가 붙어 있는 프리팹(YoutHeli 등)의 로터 필드를 먼저 리플렉션으로 읽은 뒤 비활성화
            ExtractRotorHintsFromScripts(heliObj, out Transform scriptMain, out Transform scriptTail);
            DisableCombatFlightScripts(heliObj);

            BindRotorSpinner(heliObj, scriptMain, scriptTail);
            SetupRotorAudio(heliObj);
            return heliObj;
        }

        private void BindRotorSpinner(GameObject heliObj, Transform scriptMain, Transform scriptTail)
        {
            FindRotorsRobust(heliObj.transform, scriptMain, scriptTail, out Transform main, out Transform tail);

            var spinner = heliObj.GetComponent<Ch4HeliRotorSpinner>();
            if (spinner == null) spinner = heliObj.AddComponent<Ch4HeliRotorSpinner>();

            spinner.mainRotor = main;
            spinner.mainSpinAxis = main != null ? DetectThinLocalAxis(main, Vector3.up) : Vector3.up;
            spinner.tailRotor = tail;
            spinner.tailSpinAxis = tail != null ? DetectThinLocalAxis(tail, Vector3.right) : Vector3.right;
            spinner.mainRotorRpmDegrees = mainRotorRpmDegrees;
            spinner.tailRotorRpmDegrees = tailRotorRpmDegrees;
            spinner.speedMultiplier = 1f;
            spinner.spinning = true;
            activeSpinner = spinner;

            Debug.Log($"[Ch4Heli] '{heliObj.name}' 프로펠러 바인딩 → 메인: {(main != null ? main.name : "없음")} (축 {spinner.mainSpinAxis}), 보조(꼬리): {(tail != null ? tail.name : "없음")} (축 {spinner.tailSpinAxis})");
        }

        /// <summary>
        /// 헬기 프리팹에 원래 붙어 있던 스크립트(YoutHeli 등)의 Transform/GameObject 필드에서
        /// 메인·꼬리 로터 참조를 리플렉션으로 우선 추출한다.
        /// </summary>
        private static void ExtractRotorHintsFromScripts(GameObject heliObj, out Transform mainHint, out Transform tailHint)
        {
            mainHint = null;
            tailHint = null;

            foreach (var mb in heliObj.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb is Ch4HeliRotorSpinner) continue;
                var type = mb.GetType();
                var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < fields.Length; i++)
                {
                    var f = fields[i];
                    if (f.FieldType != typeof(Transform) && f.FieldType != typeof(GameObject)) continue;
                    string fn = f.Name.ToLowerInvariant();
                    bool looksRotor = fn.Contains("rotor") || fn.Contains("prop") || fn.Contains("blade") || fn.Contains("fan") || fn.Contains("helix");
                    if (!looksRotor) continue;

                    object val = f.GetValue(mb);
                    Transform tr = val as Transform ?? (val as GameObject)?.transform;
                    if (tr == null || tr == heliObj.transform) continue;

                    bool isTail = fn.Contains("tail") || fn.Contains("back") || fn.Contains("rear") || fn.Contains("sub") || fn.Contains("aux") || fn.Contains("small");
                    if (isTail && tailHint == null) tailHint = tr;
                    else if (!isTail && mainHint == null) mainHint = tr;
                }
            }
        }

        private static void DisableCombatFlightScripts(GameObject heliObj)
        {
            foreach (var rb in heliObj.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
            foreach (var mb in heliObj.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb is Ch4HeliRotorSpinner) continue;
                string typeName = mb.GetType().Name;
                if (typeName.Contains("Helicopter") || typeName.Contains("Heli") || typeName.Contains("Flight") || typeName.Contains("Rotor"))
                {
                    mb.enabled = false;
                }
            }
            foreach (var cam in heliObj.GetComponentsInChildren<Camera>(true))
            {
                cam.enabled = false;
            }
            foreach (var listener in heliObj.GetComponentsInChildren<AudioListener>(true))
            {
                listener.enabled = false;
            }
        }

        /// <summary>
        /// 1) 스크립트 필드 힌트 → 2) 확장 이름 패턴(Rotor/Propeller/Blade/Fan/Tail/Back/Sub 등)
        /// → 3) 기하학적 메쉬 형태(상단 수평 대형 날개 / 후미 소형 수직 날개) 3단계로 메인·보조 로터를 찾는다.
        /// </summary>
        private static void FindRotorsRobust(Transform root, Transform mainHint, Transform tailHint, out Transform main, out Transform tail)
        {
            main = mainHint;
            tail = tailHint;

            var all = root.GetComponentsInChildren<Transform>(true);
            var genericRotorCandidates = new List<Transform>();

            // 2단계: 확장 이름 검색
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                if (tr == null || tr == root) continue;
                string n = tr.name.ToLowerInvariant();

                bool isTailName = n.Contains("tailrotor") || n.Contains("tail_rotor") || n.Contains("tail rotor")
                                  || n.Contains("tailprop") || n.Contains("tail_prop") || n.Contains("tailblade") || n.Contains("tail_blade")
                                  || n.Contains("backrotor") || n.Contains("back_rotor") || n.Contains("backprop") || n.Contains("back_prop")
                                  || n.Contains("rearrotor") || n.Contains("rear_rotor") || n.Contains("subrotor") || n.Contains("sub_rotor")
                                  || ((n.Contains("tail") || n.Contains("back") || n.Contains("rear") || n.Contains("sub") || n.Contains("보조") || n.Contains("꼬리"))
                                      && (n.Contains("rotor") || n.Contains("prop") || n.Contains("blade") || n.Contains("fan") || n.Contains("wing") || n.Contains("프로펠러") || n.Contains("로터")));

                bool isMainName = !isTailName && (
                                  n.Contains("mainrotor") || n.Contains("main_rotor") || n.Contains("main rotor")
                                  || n.Contains("mainprop") || n.Contains("main_prop") || n.Contains("toprotor") || n.Contains("top_rotor")
                                  || n.Contains("topprop") || n.Contains("top_prop") || n.Contains("bigrotor") || n.Contains("mainblade")
                                  || ((n.Contains("main") || n.Contains("top") || n.Contains("upper") || n.Contains("메인"))
                                      && (n.Contains("rotor") || n.Contains("prop") || n.Contains("blade") || n.Contains("fan") || n.Contains("프로펠러") || n.Contains("로터"))));

                if (tail == null && isTailName)
                {
                    tail = tr;
                    continue;
                }
                if (main == null && isMainName)
                {
                    main = tr;
                    continue;
                }

                if (n.Contains("rotor") || n.Contains("propeller") || n.Contains("prop") || n.Contains("blade") || n.Contains("helix") || n.Contains("프로펠러") || n.Contains("로터"))
                {
                    genericRotorCandidates.Add(tr);
                }
            }

            // 이름에 Main/Tail 구분 없이 "Propeller", "Blade" 등만 여러 개 있는 경우 크기·위치로 메인/보조 구분
            if ((main == null || tail == null) && genericRotorCandidates.Count > 0)
            {
                // 상위 부모가 이미 후보에 포함된 자식 날개는 제외하고 루트 피벗만 남긴다.
                var pivots = FilterTopMostCandidates(genericRotorCandidates);
                Transform widest = null;
                float widestSpan = -1f;
                Transform smallestOrRear = null;
                float bestTailScore = float.MinValue;

                foreach (var tr in pivots)
                {
                    if (tr == main || tr == tail) continue;
                    Bounds lb = ComputeBoundsInSpace(root, tr);
                    float span = Mathf.Max(lb.size.x, Mathf.Max(lb.size.y, lb.size.z));
                    if (span > widestSpan)
                    {
                        widestSpan = span;
                        widest = tr;
                    }
                }

                if (main == null && widest != null) main = widest;

                foreach (var tr in pivots)
                {
                    if (tr == main || tr == tail) continue;
                    Bounds lb = ComputeBoundsInSpace(root, tr);
                    float span = Mathf.Max(lb.size.x, Mathf.Max(lb.size.y, lb.size.z));
                    // 꼬리 프로펠러는 중심에서 뒤쪽(-Z 또는 먼 거리)에 있으며 메인보다 작다
                    float score = Mathf.Abs(lb.center.z) * 1.6f - span * 0.4f;
                    if (score > bestTailScore)
                    {
                        bestTailScore = score;
                        smallestOrRear = tr;
                    }
                }

                if (tail == null && smallestOrRear != null) tail = smallestOrRear;
            }

            // 3단계: 이름 기반 탐색에 완전히 실패한 경우 메쉬 기하 형태(상단 수평 원반 / 후미 소형 수직 날개)로 자동 추론
            if (main == null || tail == null)
            {
                Bounds totalBounds = ComputeBoundsInSpace(root, root);
                float totalHeight = Mathf.Max(0.5f, totalBounds.size.y);
                float totalLength = Mathf.Max(1.0f, Mathf.Max(totalBounds.size.x, totalBounds.size.z));

                float bestMainScore = float.MinValue;
                float bestTailScore = float.MinValue;
                Transform geoMain = null;
                Transform geoTail = null;

                var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var mr = renderers[i];
                    if (mr == null || mr.transform == root || mr.transform == main || mr.transform == tail) continue;
                    Bounds b = ComputeBoundsInSpace(root, mr.transform);
                    float maxHoriz = Mathf.Max(b.size.x, b.size.z);
                    float maxDim = Mathf.Max(maxHoriz, b.size.y);

                    // 메인 로터 조건: 상단 35% 높이 + 납작한 수평 날개 + 충분한 폭
                    if (main == null && b.center.y > totalBounds.min.y + totalHeight * 0.62f
                        && b.size.y < maxHoriz * 0.35f && maxHoriz > totalLength * 0.35f)
                    {
                        float score = maxHoriz * 2f + (b.center.y - totalBounds.min.y);
                        if (score > bestMainScore)
                        {
                            bestMainScore = score;
                            geoMain = mr.transform;
                        }
                    }

                    // 꼬리 로터 조건: 헬기 전후 끝단(중심에서 35% 이상 떨어진 위치) + 납작한 소형 날개
                    float distFromCenterXZ = new Vector2(b.center.x - totalBounds.center.x, b.center.z - totalBounds.center.z).magnitude;
                    float minDim = Mathf.Min(b.size.x, Mathf.Min(b.size.y, b.size.z));
                    if (tail == null && mr.transform != geoMain
                        && distFromCenterXZ > totalLength * 0.32f
                        && maxDim > 0.25f && maxDim < totalLength * 0.32f
                        && minDim < maxDim * 0.35f)
                    {
                        float score = distFromCenterXZ * 2f + (b.center.y - totalBounds.min.y) * 0.5f;
                        if (score > bestTailScore)
                        {
                            bestTailScore = score;
                            geoTail = mr.transform;
                        }
                    }
                }

                if (main == null && geoMain != null) main = geoMain;
                if (tail == null && geoTail != null) tail = geoTail;
            }
        }

        private static List<Transform> FilterTopMostCandidates(List<Transform> list)
        {
            var result = new List<Transform>();
            for (int i = 0; i < list.Count; i++)
            {
                var tr = list[i];
                bool hasAncestorInList = false;
                for (int j = 0; j < list.Count; j++)
                {
                    if (i != j && tr.IsChildOf(list[j]))
                    {
                        hasAncestorInList = true;
                        break;
                    }
                }
                if (!hasAncestorInList) result.Add(tr);
            }
            return result;
        }

        private static Bounds ComputeBoundsInSpace(Transform referenceSpace, Transform target)
        {
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            Matrix4x4 worldToRef = referenceSpace.worldToLocalMatrix;
            bool has = false;
            Bounds result = new Bounds(Vector3.zero, Vector3.zero);

            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                Bounds lb = ren.localBounds;
                Matrix4x4 m = worldToRef * ren.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents, new Vector3(
                        (c & 1) == 0 ? -1f : 1f,
                        (c & 2) == 0 ? -1f : 1f,
                        (c & 4) == 0 ? -1f : 1f));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!has) { result = new Bounds(p, Vector3.zero); has = true; }
                    else result.Encapsulate(p);
                }
            }

            if (!has)
            {
                Vector3 p = referenceSpace.InverseTransformPoint(target.position);
                return new Bounds(p, Vector3.zero);
            }
            return result;
        }

        /// <summary>
        /// 프로펠러 메쉬의 로컬 바운드 중 가장 얇은 축(= 블레이드 원반의 법선 축)을 찾아
        /// FBX 내보내기 축(Y-Up / Z-Up)과 무관하게 프로펠러가 정확히 제자리 회전하도록 보정한다.
        /// </summary>
        private static Vector3 DetectThinLocalAxis(Transform rotor, Vector3 fallbackAxis)
        {
            Bounds localB = ComputeBoundsInSpace(rotor, rotor);
            Vector3 s = localB.size;
            if (s.sqrMagnitude < 0.0001f) return fallbackAxis;

            if (s.x <= s.y && s.x <= s.z) return Vector3.right;
            if (s.y <= s.x && s.y <= s.z) return Vector3.up;
            return Vector3.forward;
        }

        private void SetupRotorAudio(GameObject heliObj)
        {
            rotorAudio = heliObj.GetComponent<AudioSource>();
            if (rotorAudio == null) rotorAudio = heliObj.AddComponent<AudioSource>();
            rotorAudio.clip = Ch4SharedAssets.RotorLoopClip;
            rotorAudio.loop = true;
            rotorAudio.spatialBlend = 1f;
            rotorAudio.minDistance = 12f;
            rotorAudio.maxDistance = 160f;
            rotorAudio.rolloffMode = AudioRolloffMode.Linear;
            rotorAudio.volume = 0.55f * SuppliedAudio.Volume;
            rotorAudio.pitch = 0.95f;
            rotorAudio.Play();
        }

        private void SetActiveSpinnerMultiplier(float mult)
        {
            if (activeSpinner != null)
            {
                activeSpinner.spinning = true;
                activeSpinner.speedMultiplier = mult;
            }
        }

        /// <summary>
        /// 연출 3: 박진웅을 태운 헬기가 이륙한 뒤 멈추지 않고 저 멀리 하늘로 천천히 계속 날아가는 비행 시퀀스.
        /// (대사가 끝날 때까지 코루틴이 끊기지 않고 계속 비행하며, 연출 종료 시 호출자가 정리한다.)
        /// </summary>
        public IEnumerator PlayParkEscapeTakeoff(
            Transform heliTransform,
            Vector3 startPos,
            Vector3 escapeDirection,
            float liftHeight,
            float forwardDistance,
            float takeoffPhaseSeconds,
            Ch4CutscenePlayer cutscenePlayer)
        {
            if (heliTransform == null) yield break;
            if (activeSpinner == null || activeSpinner.transform != heliTransform)
            {
                ExtractRotorHintsFromScripts(heliTransform.gameObject, out Transform sm, out Transform st);
                BindRotorSpinner(heliTransform.gameObject, sm, st);
            }
            SetupRotorAudio(heliTransform.gameObject);

            Vector3 flatDir = new Vector3(escapeDirection.x, 0f, escapeDirection.z);
            if (flatDir.sqrMagnitude < 0.01f) flatDir = heliTransform.forward;
            flatDir.Normalize();

            Quaternion baseYaw = Quaternion.LookRotation(flatDir, Vector3.up);
            heliTransform.SetPositionAndRotation(startPos, baseYaw);

            // 1단계: 부드러운 이륙 및 저속 가속 (takeoffSeconds 동안 상승 + 전방 기수 기울임)
            float takeoffDur = Mathf.Max(2.2f, takeoffPhaseSeconds * 0.48f);
            float initialForward = Mathf.Clamp(forwardDistance * 0.24f, 18f, 36f);
            float initialLift = Mathf.Clamp(liftHeight * 0.65f, 12f, 24f);
            float elapsed = 0f;
            Vector3 currentPos = startPos;

            while (elapsed < takeoffDur && heliTransform != null && heliTransform.gameObject.activeInHierarchy)
            {
                if (Time.timeScale <= 0f) { yield return null; continue; }
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / takeoffDur);

                float riseT = Mathf.SmoothStep(0f, 1f, t);
                float fwdT = Mathf.Pow(t, 1.75f);

                currentPos = startPos + Vector3.up * (initialLift * riseT) + flatDir * (initialForward * fwdT);
                float pitchForward = Mathf.Lerp(0f, 13f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.18f) / 0.82f)));
                float bank = Mathf.Sin(t * Mathf.PI) * 5.5f;

                heliTransform.SetPositionAndRotation(currentPos, baseYaw * Quaternion.Euler(pitchForward, 0f, -bank));
                SetActiveSpinnerMultiplier(Mathf.Lerp(0.9f, 1.25f, t));
                if (rotorAudio != null) rotorAudio.pitch = Mathf.Lerp(0.88f, 1.12f, t);

                if (cutscenePlayer != null)
                {
                    cutscenePlayer.LookCutsceneCameraAt(currentPos + Vector3.up * 1.5f);
                }

                yield return null;
            }

            // 2단계: 공중에서 절대 멈추지 않고 저 멀리 하늘로 천천히 꾸준히 날아가는 연속 순항!
            float cruiseElapsed = 0f;
            while (heliTransform != null && heliTransform.gameObject.activeInHierarchy)
            {
                if (Time.timeScale <= 0f) { yield return null; continue; }
                float dt = Time.deltaTime;
                cruiseElapsed += dt;

                // 서서히 속도를 붙이되 멀리 날아가는 실루엣이 잘 보이도록 부드럽고 여유 있는 속도 유지
                float speedRamp = Mathf.Lerp(parkEscapeCruiseSpeed * 0.85f, parkEscapeCruiseSpeed * 1.35f, Mathf.Clamp01(cruiseElapsed / 10f));
                float swayY = Mathf.Sin(cruiseElapsed * 1.4f) * 0.45f;
                float swayRoll = Mathf.Sin(cruiseElapsed * 1.1f) * 3.5f;

                currentPos += flatDir * (speedRamp * dt) + Vector3.up * (parkEscapeClimbSpeed * dt);
                Vector3 displayPos = currentPos + Vector3.up * swayY;

                heliTransform.SetPositionAndRotation(displayPos, baseYaw * Quaternion.Euler(13f, 0f, swayRoll));
                SetActiveSpinnerMultiplier(1.30f);

                if (cutscenePlayer != null)
                {
                    cutscenePlayer.LookCutsceneCameraAt(displayPos + Vector3.up * 1.4f);
                }

                yield return null;
            }
        }

        /// <summary>
        /// 전투 3 종료 후: 아군 헬기가 착륙 구역(landingPos)으로 부드럽게 하강·착륙한다.
        /// </summary>
        public IEnumerator PlayAllyDescendToPad(
            Transform heliTransform,
            Vector3 landingPos,
            Quaternion landingRot,
            float approachHeight,
            float approachBackOffset,
            float duration)
        {
            if (heliTransform == null) yield break;
            if (activeSpinner == null || activeSpinner.transform != heliTransform)
            {
                ExtractRotorHintsFromScripts(heliTransform.gameObject, out Transform sm, out Transform st);
                BindRotorSpinner(heliTransform.gameObject, sm, st);
            }
            SetupRotorAudio(heliTransform.gameObject);

            Vector3 startPos = landingPos + Vector3.up * approachHeight - (landingRot * Vector3.forward) * approachBackOffset;
            heliTransform.SetPositionAndRotation(startPos, landingRot);

            float elapsed = 0f;
            while (elapsed < duration && heliTransform != null)
            {
                if (Time.timeScale <= 0f) { yield return null; continue; }
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smooth = Mathf.SmoothStep(0f, 1f, t);

                Vector3 pos = Vector3.Lerp(startPos, landingPos, smooth);
                float flarePitch = Mathf.Sin(t * Mathf.PI) * -10f;
                float sway = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * 3f;

                heliTransform.SetPositionAndRotation(pos, landingRot * Quaternion.Euler(flarePitch, 0f, sway));
                SetActiveSpinnerMultiplier(Mathf.Lerp(1.25f, 0.92f, t));
                if (rotorAudio != null) rotorAudio.pitch = Mathf.Lerp(1.1f, 0.92f, t);
                yield return null;
            }

            if (heliTransform != null)
            {
                heliTransform.SetPositionAndRotation(landingPos, landingRot);
                SetActiveSpinnerMultiplier(0.88f);
            }
        }

        /// <summary>
        /// 연출 4 최종: 플레이어 탑승 후 헬리콥터가 '처음 스폰되었던 방향의 하늘쪽'으로 날아가는 엔딩 시퀀스.
        /// </summary>
        public IEnumerator PlayAllyFlyawayTowardSpawnSky(
            Transform heliTransform,
            Vector3 landingPos,
            Vector3 initialSpawnPosition,
            float skyAltitudeGain,
            float flyDistance,
            float duration,
            Ch4CutscenePlayer cutscenePlayer)
        {
            if (heliTransform == null) yield break;
            if (activeSpinner == null || activeSpinner.transform != heliTransform)
            {
                ExtractRotorHintsFromScripts(heliTransform.gameObject, out Transform sm, out Transform st);
                BindRotorSpinner(heliTransform.gameObject, sm, st);
            }

            Vector3 dirToSpawn = initialSpawnPosition - landingPos;
            dirToSpawn.y = 0f;
            if (dirToSpawn.sqrMagnitude < 0.05f) dirToSpawn = heliTransform.forward;
            dirToSpawn.Normalize();

            Quaternion startRot = heliTransform.rotation;
            Quaternion targetYaw = Quaternion.LookRotation(dirToSpawn, Vector3.up);

            float elapsed = 0f;
            while (elapsed < duration && heliTransform != null)
            {
                if (Time.timeScale <= 0f) { yield return null; continue; }
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                float turnT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.38f));
                float liftT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.5f));
                float cruiseT = Mathf.Pow(Mathf.Clamp01((t - 0.22f) / 0.78f), 1.65f);

                Vector3 pos = landingPos
                              + Vector3.up * (10f * liftT + skyAltitudeGain * cruiseT)
                              + dirToSpawn * (flyDistance * cruiseT);

                Quaternion yaw = Quaternion.Slerp(startRot, targetYaw, turnT);
                float pitchForward = Mathf.Lerp(0f, 16f, Mathf.SmoothStep(0f, 1f, (t - 0.22f) / 0.45f));
                float bank = Mathf.Sin(turnT * Mathf.PI) * 14f;

                heliTransform.SetPositionAndRotation(pos, yaw * Quaternion.Euler(pitchForward, 0f, -bank));
                SetActiveSpinnerMultiplier(Mathf.Lerp(0.95f, 1.45f, t));
                if (rotorAudio != null) rotorAudio.pitch = Mathf.Lerp(0.92f, 1.22f, t);

                if (cutscenePlayer != null)
                {
                    cutscenePlayer.LookCutsceneCameraAt(pos + Vector3.up * 1.2f);
                }

                yield return null;
            }
        }

        public void StopAudio()
        {
            if (activeSpinner != null) activeSpinner.spinning = false;
            if (rotorAudio != null) rotorAudio.Stop();
        }

        private static GameObject CreateFallbackHelicopter(Vector3 position, Quaternion rotation, string name)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(position, rotation);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Fuselage";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(2.2f, 3.2f, 2.0f);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            Destroy(body.GetComponent<Collider>());

            var tailBoom = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tailBoom.name = "TailBoom";
            tailBoom.transform.SetParent(root.transform, false);
            tailBoom.transform.localScale = new Vector3(0.45f, 0.55f, 4.6f);
            tailBoom.transform.localPosition = new Vector3(0f, 1.9f, -4.1f);
            Destroy(tailBoom.GetComponent<Collider>());

            var rotorPivot = new GameObject("MainRotor");
            rotorPivot.transform.SetParent(root.transform, false);
            rotorPivot.transform.localPosition = new Vector3(0f, 3.05f, 0.1f);
            var blade1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade1.transform.SetParent(rotorPivot.transform, false);
            blade1.transform.localScale = new Vector3(9.5f, 0.08f, 0.35f);
            Destroy(blade1.GetComponent<Collider>());
            var blade2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade2.transform.SetParent(rotorPivot.transform, false);
            blade2.transform.localScale = new Vector3(0.35f, 0.08f, 9.5f);
            Destroy(blade2.GetComponent<Collider>());

            var tailPivot = new GameObject("TailRotor");
            tailPivot.transform.SetParent(root.transform, false);
            tailPivot.transform.localPosition = new Vector3(0.35f, 2.05f, -6.2f);
            var tBlade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tBlade.transform.SetParent(tailPivot.transform, false);
            tBlade.transform.localScale = new Vector3(0.08f, 1.6f, 0.18f);
            Destroy(tBlade.GetComponent<Collider>());

            return root;
        }
    }
}
