using System.Collections;
using DeliveryService.Mok;
using UnityEngine;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 챕터 4 헬리콥터 연출 전용 컴포넌트.
    /// - 연출 3: 박진웅이 탑승한 헬리콥터의 이륙 및 회담장 이탈 비행.
    /// - 연출 4: 아군 헬리콥터의 착륙 구역 하강 → 탑승 후 플레이어 최초 스폰 방향 하늘로의 이륙/추격 비행.
    /// (YoutHeli.prefab 또는 임의의 헬기 프리팹을 지원하며 로터 이름 자동 탐색 + 사운드 재생 포함)
    /// </summary>
    public sealed class Ch4HelicopterSequence : MonoBehaviour
    {
        [Header("로터 회전 속도")]
        public float mainRotorRpmDegrees = 1150f;
        public float tailRotorRpmDegrees = 1950f;

        private Transform activeHeli;
        private Transform mainRotor;
        private Transform tailRotor;
        private AudioSource rotorAudio;
        private bool rotorsSpinning;
        private float rotorSpeedMultiplier = 1f;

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

            // 전투용 헬기 스크립트가 붙어 있는 프리팹(YoutHeli 등)이라면 컷신 중 자동 AI/조종 충돌을 방지한다.
            DisableCombatFlightScripts(heliObj);

            activeHeli = heliObj.transform;
            FindRotors(activeHeli, out mainRotor, out tailRotor);
            SetupRotorAudio(heliObj);
            rotorsSpinning = true;
            rotorSpeedMultiplier = 1f;
            return heliObj;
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
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (typeName.Contains("Helicopter") || typeName.Contains("Heli"))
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

        private static void FindRotors(Transform root, out Transform main, out Transform tail)
        {
            main = null;
            tail = null;
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr == root) continue;
                string n = tr.name.ToLowerInvariant();
                if (main == null && (n.Contains("mainrotor") || n.Contains("main_rotor") || n.Contains("toprotor") || (n.Contains("rotor") && !n.Contains("tail"))))
                {
                    main = tr;
                }
                else if (tail == null && (n.Contains("tailrotor") || n.Contains("tail_rotor") || (n.Contains("tail") && n.Contains("blade"))))
                {
                    tail = tr;
                }
            }
        }

        private void SetupRotorAudio(GameObject heliObj)
        {
            rotorAudio = heliObj.GetComponent<AudioSource>();
            if (rotorAudio == null) rotorAudio = heliObj.AddComponent<AudioSource>();
            rotorAudio.clip = Ch4SharedAssets.RotorLoopClip;
            rotorAudio.loop = true;
            rotorAudio.spatialBlend = 1f;
            rotorAudio.minDistance = 12f;
            rotorAudio.maxDistance = 140f;
            rotorAudio.rolloffMode = AudioRolloffMode.Linear;
            rotorAudio.volume = 0.55f * SuppliedAudio.Volume;
            rotorAudio.pitch = 0.95f;
            rotorAudio.Play();
        }

        /// <summary>
        /// 연출 3: 박진웅을 태운 헬기가 이륙해 회담장 상공을 벗어나는 비행 시퀀스.
        /// </summary>
        public IEnumerator PlayParkEscapeTakeoff(
            Transform heliTransform,
            Vector3 startPos,
            Vector3 escapeDirection,
            float liftHeight,
            float forwardDistance,
            float duration,
            Ch4CutscenePlayer cutscenePlayer)
        {
            if (heliTransform == null) yield break;
            activeHeli = heliTransform;
            FindRotors(activeHeli, out mainRotor, out tailRotor);
            SetupRotorAudio(heliTransform.gameObject);
            rotorsSpinning = true;

            Vector3 flatDir = new Vector3(escapeDirection.x, 0f, escapeDirection.z);
            if (flatDir.sqrMagnitude < 0.01f) flatDir = heliTransform.forward;
            flatDir.Normalize();

            Quaternion baseYaw = Quaternion.LookRotation(flatDir, Vector3.up);
            heliTransform.SetPositionAndRotation(startPos, baseYaw);

            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (Time.timeScale <= 0f) { yield return null; continue; }
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // 전반부 수직 상승 → 후반부 기수를 숙이고 빠르게 가속 이탈
                float riseT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.55f));
                float accelT = Mathf.Pow(Mathf.Clamp01((t - 0.2f) / 0.8f), 1.85f);

                Vector3 pos = startPos + Vector3.up * (liftHeight * riseT + 22f * accelT) + flatDir * (forwardDistance * accelT);
                float pitchForward = Mathf.Lerp(0f, 18f, Mathf.SmoothStep(0f, 1f, (t - 0.15f) / 0.5f));
                float bank = Mathf.Sin(t * Mathf.PI) * 8f;

                heliTransform.SetPositionAndRotation(pos, baseYaw * Quaternion.Euler(pitchForward, 0f, -bank));
                rotorSpeedMultiplier = Mathf.Lerp(0.85f, 1.35f, t);
                if (rotorAudio != null) rotorAudio.pitch = Mathf.Lerp(0.85f, 1.18f, t);

                if (cutscenePlayer != null)
                {
                    cutscenePlayer.LookCutsceneCameraAt(pos + Vector3.up * 1.5f);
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
            activeHeli = heliTransform;
            FindRotors(activeHeli, out mainRotor, out tailRotor);
            SetupRotorAudio(heliTransform.gameObject);
            rotorsSpinning = true;

            Vector3 startPos = landingPos + Vector3.up * approachHeight - (landingRot * Vector3.forward) * approachBackOffset;
            heliTransform.SetPositionAndRotation(startPos, landingRot);

            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (Time.timeScale <= 0f) { yield return null; continue; }
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smooth = Mathf.SmoothStep(0f, 1f, t);

                Vector3 pos = Vector3.Lerp(startPos, landingPos, smooth);
                // 착륙 직전 기수를 살짝 들어 감속(플레어)하는 자연스러운 헬기 착륙 연출
                float flarePitch = Mathf.Sin(t * Mathf.PI) * -10f;
                float sway = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * 3f;

                heliTransform.SetPositionAndRotation(pos, landingRot * Quaternion.Euler(flarePitch, 0f, sway));
                rotorSpeedMultiplier = Mathf.Lerp(1.25f, 0.9f, t);
                if (rotorAudio != null) rotorAudio.pitch = Mathf.Lerp(1.1f, 0.92f, t);
                yield return null;
            }

            heliTransform.SetPositionAndRotation(landingPos, landingRot);
            rotorSpeedMultiplier = 0.85f;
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
            activeHeli = heliTransform;
            FindRotors(activeHeli, out mainRotor, out tailRotor);
            rotorsSpinning = true;

            Vector3 dirToSpawn = initialSpawnPosition - landingPos;
            dirToSpawn.y = 0f;
            if (dirToSpawn.sqrMagnitude < 0.05f) dirToSpawn = heliTransform.forward;
            dirToSpawn.Normalize();

            Quaternion startRot = heliTransform.rotation;
            Quaternion targetYaw = Quaternion.LookRotation(dirToSpawn, Vector3.up);

            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (Time.timeScale <= 0f) { yield return null; continue; }
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // 0~30%: 수직 이륙 & 스폰 방향으로 선회 / 30~100%: 하늘 높이 상승하며 스폰 방향 상공으로 비행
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
                rotorSpeedMultiplier = Mathf.Lerp(0.9f, 1.45f, t);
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
            rotorsSpinning = false;
            if (rotorAudio != null) rotorAudio.Stop();
        }

        private void Update()
        {
            if (!rotorsSpinning || Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            if (mainRotor != null)
            {
                mainRotor.Rotate(Vector3.up, mainRotorRpmDegrees * rotorSpeedMultiplier * dt, Space.Self);
            }
            if (tailRotor != null)
            {
                tailRotor.Rotate(Vector3.right, tailRotorRpmDegrees * rotorSpeedMultiplier * dt, Space.Self);
            }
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

