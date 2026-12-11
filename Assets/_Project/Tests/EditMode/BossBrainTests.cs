using System.Collections.Generic;
using Hordebreak.Core;
using Hordebreak.Data;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class BossBrainTests
    {
        private static BossAttack Slam => new BossAttack(BossAttackKind.Slam, cooldown: 2f, windup: 1f);
        private static BossAttack Charge => new BossAttack(BossAttackKind.Charge, cooldown: 3f, windup: 0.5f, duration: 0.8f);

        [Test]
        public void NoAttacks_OnlyChases()
        {
            var brain = new BossBrain();
            Assert.AreEqual(BossEvent.None, brain.Advance(100f));
            Assert.AreEqual(BossState.Chasing, brain.State);
            Assert.IsTrue(brain.Walks);
        }

        [Test]
        public void Cooldown_Passed_StartsTheWindup()
        {
            var brain = new BossBrain(new List<BossAttack> { Slam });
            Assert.AreEqual(BossEvent.None, brain.Advance(1.9f));
            Assert.AreEqual(BossEvent.WindupStarted, brain.Advance(0.2f));
            Assert.AreEqual(BossState.Windup, brain.State);
            Assert.IsFalse(brain.Walks, "a boss stands still while its attack shows");
        }

        [Test]
        public void Slam_LandsThenRecovers_WithNoActingTime()
        {
            var brain = new BossBrain(new List<BossAttack> { Slam });
            brain.Advance(2f);
            Assert.AreEqual(BossEvent.Landed, brain.Advance(1f));
            Assert.AreEqual(BossState.Recovering, brain.State);
        }

        [Test]
        public void Charge_ActsForItsDuration()
        {
            var brain = new BossBrain(new List<BossAttack> { Charge });
            brain.Advance(3f);
            Assert.AreEqual(BossEvent.Landed, brain.Advance(0.5f));
            Assert.AreEqual(BossState.Acting, brain.State);
            Assert.AreEqual(BossEvent.None, brain.Advance(0.5f));
            Assert.AreEqual(BossEvent.ActEnded, brain.Advance(0.3f));
            Assert.AreEqual(BossState.Recovering, brain.State);
        }

        [Test]
        public void AfterRecovering_TheNextAttackComesUp()
        {
            var brain = new BossBrain(new List<BossAttack> { Slam, Charge });
            brain.Advance(2f);
            brain.Advance(1f);
            brain.Advance(BossBrain.RecoverSeconds);
            Assert.AreEqual(BossState.Chasing, brain.State);
            Assert.AreEqual(1, brain.AttackIndex);
            Assert.AreEqual(BossAttackKind.Charge, brain.Current.Kind);
        }

        [Test]
        public void Cycle_WrapsBackToTheFirstAttack()
        {
            var brain = new BossBrain(new List<BossAttack> { Slam });
            brain.Advance(2f);
            brain.Advance(1f);
            brain.Advance(BossBrain.RecoverSeconds);
            Assert.AreEqual(0, brain.AttackIndex);
        }

        [Test]
        public void Reset_StartsANewBossFromTheTop()
        {
            var brain = new BossBrain(new List<BossAttack> { Slam, Charge });
            brain.Advance(2f);
            brain.Reset(new List<BossAttack> { Charge });
            Assert.AreEqual(BossState.Chasing, brain.State);
            Assert.AreEqual(0, brain.AttackIndex);
            Assert.AreEqual(0f, brain.StateTime);
        }
    }
}
