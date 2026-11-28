using System.Reflection;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Scripts.Model.Items;
using Hagalaz.Game.Scripts.Skills.Combat.Melee.Weapons;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Equipment;

[TestClass]
public sealed class MeleeSpecialAttackTests
{
    [TestMethod]
    [DataRow(typeof(ArmadylGodsword), 11694, 11989, 2113, 500)]
    [DataRow(typeof(SaradominGodsword), 11698, 12019, 2109, 500)]
    [DataRow(typeof(ZamorakGodsword), 11700, 7070, 1221, 600)]
    public void GodswordSpecial_RendersAndQueuesMeleeHitAndAppliesWeaponEffect(
        Type weaponType, int itemId, int animationId, int graphicId, int energy)
    {
        var script = (EquipmentScript)Activator.CreateInstance(weaponType)!;
        var item = Substitute.For<IItem>();
        var attacker = Substitute.For<ICharacter>();
        var victim = Substitute.For<ICreature>();
        var combat = Substitute.For<ICreatureCombat, ICharacterCombat>();
        attacker.Combat.Returns(combat);
        ((ICharacterCombat)combat).GetMeleeDamage(victim, true).Returns(300);
        ((ICharacterCombat)combat).GetMeleeMaxHit(victim, false).Returns(450);
        victim.Freeze(34, 40).Returns(true);
        var hit = new AttackParams { Target = victim.Handle, DamageType = DamageType.FullMelee, Damage = 300, MaxDamage = 450 };

        script.PerformSpecialAttack(item, attacker, victim);

        Assert.Contains(itemId, weaponType.GetCustomAttribute<EquipmentScriptMetaDataAttribute>()!.ItemIds);
        Assert.AreEqual(energy, script.GetRequiredSpecialEnergyAmount(item, attacker));
        Received.InOrder(() =>
        {
            attacker.QueueAnimation(Arg.Is<IAnimation>(animation => animation != null && animation.Id == animationId));
            attacker.QueueGraphic(Arg.Is<IGraphic>(graphic => graphic != null && graphic.Id == graphicId));
            combat.PerformAttack(hit);
        });
        if (script is SaradominGodsword)
        {
            attacker.Statistics.Received(1).HealLifePoints(150);
            attacker.Statistics.Received(1).HealPrayerPoints(75);
        }
        if (script is ZamorakGodsword)
        {
            victim.Received(1).Freeze(34, 40);
            victim.Received(1).QueueGraphic(Arg.Is<IGraphic>(graphic => graphic != null && graphic.Id == 2104));
        }
    }
}
