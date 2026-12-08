using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DeliveryService.Mok
{
    // 조직원 증원, 엄폐 제어, 민기 지원 사격과 조직원 철수를 담당한다.
    internal sealed class ParkEscapeCombat
    {
        private readonly ParkEscapeSequence sequence;
        public ParkEscapeCombat(ParkEscapeSequence sequence)
        {
            this.sequence = sequence;
        }

        private ParkCoverActor partnerCoverActor;
        private int coverIndex;
        private int waves;
        private float nextSupport;
        private Vector3 aimPoint;
        private Animator partnerAnimator;
        private VenueFinale M => sequence.chapter.mission;
        private PlayerCombat Player => M.Player;
        public int SupportShots { get; private set; }

        public int Waves => waves;
        public void Initialize()
        {
            partnerAnimator = sequence.chapter.mingi.GetComponentInChildren<Animator>();
        }

        public void BeginCover()
        {
            coverIndex = 0;
            if (sequence.partnerCover)
            {
                partnerCoverActor = sequence.chapter.mingi.GetComponent<ParkCoverActor>();
                if (!partnerCoverActor)
                {
                    partnerCoverActor = sequence.chapter.mingi.gameObject.AddComponent<ParkCoverActor>();
                }

                partnerCoverActor.cover = sequence.partnerCover;
                partnerCoverActor.phase = 2;
            }
        }

        public void StopPartner()
        {
            if (partnerCoverActor)
            {
                partnerCoverActor.Stop();
            }
        }

        public void Reset()
        {
            StopCover();
            coverIndex = 0;
            SupportShots = 0;
            waves = 0;
            nextSupport = 0;
            progress.Clear();
        }

        public void ApplyPartnerPose()
        {
            if (sequence.Current == ParkEscapeSequence.Beat.Fight && !sequence.Injured && sequence.mingiGun.gameObject.activeSelf)
            {
                ArmedHandPose.Apply(partnerAnimator, sequence.mingiGun, aimPoint, partnerCoverActor ? partnerCoverActor.CanFire : true, false);
            }
        }

        public void SpawnWave()
        {
            var points = waves == 0 ? sequence.enemyPosts : sequence.backupPosts;
            // 거점 수보다 많이 부를 때는 같은 거점 주변에 겹치지 않게 나눠 생성된다.
            // 아직 나오지 못한 대기 인원까지 합쳐 한 웨이브 이상 쌓이지 않게 한다. (연출 뒤 한꺼번에 몰려나오는 것 방지)
            int standing = M.Enemies.Count(e => e && e.Health > 0 && !e.Npc.IsDead && !e.Npc.IsKnockedDown);
            for (int left = Mathf.Min(sequence.waveSize, sequence.maxActive - standing) - M.PendingSpawnCount; left > 0 && points.Length > 0; left -= points.Length)
                M.SpawnStreetPursuers(points, Mathf.Min(left, points.Length), 4);
            waves++;
        }

        public void PrepareParkEnemy(CitizenCombat e)
        {
            if (!e)
            {
                return;
            }

            e.ExternalAttackControl = true;
            e.usesFirearm = true;
            e.Provoke(Player);
            if (sequence.enemyCover == null || sequence.enemyCover.Length == 0)
            {
                return;
            }

            var c = e.GetComponent<ParkCoverActor>();
            if (!c)
            {
                c = e.gameObject.AddComponent<ParkCoverActor>();
                c.cover = FreeCover(e);
                c.phase = coverIndex++ * 1.6f;
            }
        }

        // 같은 엄폐 자리를 두 명이 노리면 서로 밀어내며 앞뒤로 떨린다. 살아 있는 조직원이 쓰지 않는 자리를 주고,
        // 자리가 모자라면 엄폐물 옆에 자리를 하나 더 만든다.
        private readonly List<Transform> extraCover = new List<Transform>();
        private Transform FreeCover(CitizenCombat self)
        {
            var taken = new HashSet<Transform>(M.Enemies.Where(o => o && o != self && o.Health > 0 && !o.Npc.IsDead).Select(o => o.GetComponent<ParkCoverActor>()).Where(a => a && a.cover).Select(a => a.cover));
            var all = sequence.enemyCover.Concat(extraCover).Where(t => t).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[(coverIndex + i) % all.Count];
                if (!taken.Contains(t)) return t;
            }

            var origin = sequence.enemyCover[coverIndex % sequence.enemyCover.Length];
            int n = extraCover.Count;
            // 엄폐물 옆으로 넓혀 가며 NavMesh 위이면서 벽·기둥에 몸이 끼지 않는 자리만 쓴다.
            var spot = origin.position;
            for (int k = 0; k < 12; k++)
            {
                int step = n + k;
                var candidate = origin.position + origin.right * ((step % 2 == 0 ? 1 : -1) * 1.3f * (step / 2 + 1));
                if (NavMesh.SamplePosition(candidate, out var hit, 1.5f, NavMesh.AllAreas) && !VenueFinaleEnemies.InsideGeometry(hit.position)) { spot = hit.position; break; }
            }
            var slot = new GameObject("추가 엄폐 자리 " + (n + 1)).transform;
            slot.SetPositionAndRotation(spot, origin.rotation);
            slot.SetParent(origin.parent, true);
            extraCover.Add(slot);
            return slot;
        }

        public void UpdateCover(bool allow)
        {
            foreach (var e in M.Enemies)
            {
                if (!e)
                {
                    continue;
                }

                PrepareParkEnemy(e);
                var actor = e.GetComponent<ParkCoverActor>();
                actor?.Tick(allow, Player);
                Unstick(e, actor);
            }

            if (!sequence.Injured && partnerCoverActor)
            {
                partnerCoverActor.Tick(allow, Player);
            }
        }

        // 엄폐 자리로 가다 벽에 걸려 제자리에서 떠는 조직원은 엄폐 자리로 옮긴다. 남겨 두면 전투 개시 조건을 영영 못 채운다.
        private readonly Dictionary<CitizenCombat, (Vector3 position, float since)> progress = new Dictionary<CitizenCombat, (Vector3, float)>();
        private void Unstick(CitizenCombat e, ParkCoverActor actor)
        {
            if (!actor || !actor.cover || e.Health <= 0 || e.Npc.IsDead || e.Npc.IsKnockedDown || actor.AtCover)
            {
                progress.Remove(e);
                return;
            }

            if (!progress.TryGetValue(e, out var last) || Vector3.Distance(last.position, e.transform.position) > .6f)
            {
                progress[e] = (e.transform.position, Time.time);
                return;
            }

            if (Time.time - last.since < 3f)
            {
                return;
            }

            var agent = e.GetComponent<NavMeshAgent>();
            if (agent && agent.enabled && NavMesh.SamplePosition(actor.cover.position, out var hit, 1.5f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
            else
            {
                e.transform.position = actor.cover.position;
            }

            progress.Remove(e);
        }

        public void StopCover()
        {
            foreach (var e in M.Enemies)
            {
                if (e)
                {
                    e.GetComponent<ParkCoverActor>()?.Stop();
                }
            }

            if (partnerCoverActor)
            {
                partnerCoverActor.Stop();
            }
        }

        public void ArmEnemies()
        {
            foreach (var e in M.Enemies)
            {
                if (!e || e.Health <= 0)
                {
                    continue;
                }

                if (!e.usesFirearm)
                {
                    e.usesFirearm = true;
                    e.Provoke(Player);
                }
            }
        }

        public void SupportFire()
        {
            if (partnerCoverActor && !partnerCoverActor.CanFire)
            {
                return;
            }

            var target = M.Enemies.Where(e => e && e.Health > 0 && !e.Npc.IsKnockedDown && !e.Npc.IsDead).OrderBy(e => (e.transform.position - sequence.chapter.mingi.position).sqrMagnitude).FirstOrDefault();
            if (!target)
            {
                return;
            }

            aimPoint = target.transform.position + Vector3.up * 1.25f;
            ParkEscapeCinematics.Face(sequence.chapter.mingi, aimPoint);
            if (Time.time < nextSupport)
            {
                return;
            }

            var origin = sequence.chapter.mingi.position + Vector3.up * 1.35f;
            var d = aimPoint - origin;
            if (d.magnitude > 35)
            {
                return;
            }

            // 엄폐물에 가려져도 제압 사격은 유지하되 탄환은 벽을 관통하지 않는다.
            bool struck = FirearmBallistics.Cast(origin, d.normalized, d.magnitude, sequence.chapter.mingi, out var hit);
            bool blocked = struck && !hit.transform.IsChildOf(target.transform);
            var impact = blocked ? hit.point : aimPoint;
            nextSupport = Time.time + 1.5f;
            if (struck)
            {
                BulletImpactFeedback.Play(hit);
            }

            SupportShots++;
            GunshotSound.Play(sequence.chapter.mingi.gameObject, true);
            GunShotFeedback.Fire(sequence.mingiGun, HandgunGeometry.Get(sequence.mingiGun).Muzzle);
            PrologueTracer.Spawn(sequence.mingiGun.TransformPoint(HandgunGeometry.Get(sequence.mingiGun).Muzzle), impact, new Color(1, .8f, .3f));
            if (!blocked && SupportShots % 3 == 0)
            {
                target.ReceiveBullet(Player, d.normalized, 18);
            }
        }

        public void FreezeEnemies()
        {
            StopCover();
            M.StopStorySpawning();
            foreach (var e in M.Enemies)
            {
                if (!e)
                {
                    continue;
                }

                e.ExternalAttackControl = true;
                var agent = e.GetComponent<NavMeshAgent>();
                if (agent && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                }
            }
        }

        public void UnfreezeEnemies()
        {
            foreach (var e in M.Enemies)
            {
                if (e)
                {
                    e.ExternalAttackControl = true;
                }
            }
        }

        public void RetreatGang()
        {
            foreach (var e in M.Enemies)
            {
                if (!e || e.Health <= 0 || e.Npc.IsDead || e.Npc.IsKnockedDown)
                {
                    continue;
                }

                var agent = e.GetComponent<NavMeshAgent>();
                if (!agent || !agent.enabled || !agent.isOnNavMesh)
                {
                    continue;
                }

                agent.isStopped = false;
                agent.speed = 3;
                agent.updateRotation = true;
                if (!agent.hasPath)
                {
                    agent.SetDestination(sequence.gangExit.position);
                }

                var anim = e.GetComponentInChildren<Animator>();
                ParkEscapeCinematics.SetSpeed(anim, agent.velocity.magnitude);
            }
        }
    }
}
