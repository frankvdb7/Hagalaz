using Hagalaz.Cache.Abstractions.Model;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Logic;
using NSubstitute;
using Xunit;

namespace Hagalaz.Cache.Tests.Logic
{
    public class ItemTypeLogicTests
    {
        private readonly IItemType _itemType;

        public ItemTypeLogicTests()
        {
            _itemType = Substitute.For<IItemType>();
        }

        [Fact]
        public void HasSpecialBar_ShouldReturnTrue_WhenExtraDataContainsValue()
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.HasSpecialBar, 1 } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.HasSpecialBar();

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void HasSpecialBar_ShouldReturnFalse_WhenExtraDataDoesNotContainValue()
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.HasSpecialBar();

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void HasSpecialBar_ShouldReturnFalse_WhenExtraDataIsNull()
        {
            // Arrange
            _itemType.ExtraData.Returns((Dictionary<int, object>?)null);

            // Act
            var result = _itemType.HasSpecialBar();

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void GetQuestId_ShouldReturnValue_WhenExtraDataContainsQuestId()
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.QuestId, 123 } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetQuestId();

            // Assert
            Assert.Equal(123, result);
        }

        [Fact]
        public void GetQuestId_ShouldReturnNegativeOne_WhenExtraDataDoesNotContainQuestId()
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetQuestId();

            // Assert
            Assert.Equal(-1, result);
        }

        [Fact]
        public void GetQuestId_ShouldReturnNegativeOne_WhenExtraDataIsNull()
        {
            // Arrange
            _itemType.ExtraData.Returns((Dictionary<int, object>?)null);

            // Act
            var result = _itemType.GetQuestId();

            // Assert
            Assert.Equal(-1, result);
        }

        [Fact]
        public void GetAttackSpeed_ShouldReturnValue_WhenExtraDataContainsAttackSpeed()
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.AttackSpeed, 5 } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetAttackSpeed();

            // Assert
            Assert.Equal(5, result);
        }

        [Fact]
        public void GetAttackSpeed_ShouldReturnDefault_WhenExtraDataDoesNotContainAttackSpeed()
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetAttackSpeed();

            // Assert
            Assert.Equal(4, result);
        }

        [Fact]
        public void GetAttackSpeed_ShouldReturnDefault_WhenExtraDataIsNull()
        {
            // Arrange
            _itemType.ExtraData.Returns((Dictionary<int, object>?)null);

            // Act
            var result = _itemType.GetAttackSpeed();

            // Assert
            Assert.Equal(4, result);
        }

        [Theory]
        [InlineData(ItemConstants.StabAttack, 10)]
        [InlineData(ItemConstants.SlashAttack, 20)]
        [InlineData(ItemConstants.CrushAttack, 30)]
        [InlineData(ItemConstants.MagicAttack, 40)]
        [InlineData(ItemConstants.RangeAttack, 50)]
        public void GetAttackBonus_ShouldReturnValue_WhenExtraDataContainsKey(int key, int expectedValue)
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { key, expectedValue } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = key switch
            {
                ItemConstants.StabAttack => _itemType.GetStabAttack(),
                ItemConstants.SlashAttack => _itemType.GetSlashAttack(),
                ItemConstants.CrushAttack => _itemType.GetCrushAttack(),
                ItemConstants.MagicAttack => _itemType.GetMagicAttack(),
                ItemConstants.RangeAttack => _itemType.GetRangeAttack(),
                _ => -1
            };

            // Assert
            Assert.Equal(expectedValue, result);
        }

        [Theory]
        [InlineData(ItemConstants.StabAttack)]
        [InlineData(ItemConstants.SlashAttack)]
        [InlineData(ItemConstants.CrushAttack)]
        [InlineData(ItemConstants.MagicAttack)]
        [InlineData(ItemConstants.RangeAttack)]
        public void GetAttackBonus_ShouldReturnZero_WhenExtraDataDoesNotContainKey(int key)
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = key switch
            {
                ItemConstants.StabAttack => _itemType.GetStabAttack(),
                ItemConstants.SlashAttack => _itemType.GetSlashAttack(),
                ItemConstants.CrushAttack => _itemType.GetCrushAttack(),
                ItemConstants.MagicAttack => _itemType.GetMagicAttack(),
                ItemConstants.RangeAttack => _itemType.GetRangeAttack(),
                _ => -1
            };

            // Assert
            Assert.Equal(0, result);
        }

        [Theory]
        [InlineData(ItemConstants.StabDefence, 10)]
        [InlineData(ItemConstants.SlashDefence, 20)]
        [InlineData(ItemConstants.CrushDefence, 30)]
        [InlineData(ItemConstants.MagicDefence, 40)]
        [InlineData(ItemConstants.RangeDefence, 50)]
        [InlineData(ItemConstants.SummoningDefence, 60)]
        public void GetDefenceBonus_ShouldReturnValue_WhenExtraDataContainsKey(int key, int expectedValue)
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { key, expectedValue } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = key switch
            {
                ItemConstants.StabDefence => _itemType.GetStabDefence(),
                ItemConstants.SlashDefence => _itemType.GetSlashDefence(),
                ItemConstants.CrushDefence => _itemType.GetCrushDefence(),
                ItemConstants.MagicDefence => _itemType.GetMagicDefence(),
                ItemConstants.RangeDefence => _itemType.GetRangeDefence(),
                ItemConstants.SummoningDefence => _itemType.GetSummoningDefence(),
                _ => -1
            };

            // Assert
            Assert.Equal(expectedValue, result);
        }

        [Theory]
        [InlineData(ItemConstants.StabDefence)]
        [InlineData(ItemConstants.SlashDefence)]
        [InlineData(ItemConstants.CrushDefence)]
        [InlineData(ItemConstants.MagicDefence)]
        [InlineData(ItemConstants.RangeDefence)]
        [InlineData(ItemConstants.SummoningDefence)]
        public void GetDefenceBonus_ShouldReturnZero_WhenExtraDataDoesNotContainKey(int key)
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = key switch
            {
                ItemConstants.StabDefence => _itemType.GetStabDefence(),
                ItemConstants.SlashDefence => _itemType.GetSlashDefence(),
                ItemConstants.CrushDefence => _itemType.GetCrushDefence(),
                ItemConstants.MagicDefence => _itemType.GetMagicDefence(),
                ItemConstants.RangeDefence => _itemType.GetRangeDefence(),
                ItemConstants.SummoningDefence => _itemType.GetSummoningDefence(),
                _ => -1
            };

            // Assert
            Assert.Equal(0, result);
        }

        [Theory]
        [InlineData(ItemConstants.AbsorbMeleeBonus, 10)]
        [InlineData(ItemConstants.AbsorbMageBonus, 20)]
        [InlineData(ItemConstants.AbsorbRangeBonus, 30)]
        public void GetAbsorbBonus_ShouldReturnValue_WhenExtraDataContainsKey(int key, int expectedValue)
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { key, expectedValue } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = key switch
            {
                ItemConstants.AbsorbMeleeBonus => _itemType.GetAbsorbMeleeBonus(),
                ItemConstants.AbsorbMageBonus => _itemType.GetAbsorbMageBonus(),
                ItemConstants.AbsorbRangeBonus => _itemType.GetAbsorbRangeBonus(),
                _ => -1
            };

            // Assert
            Assert.Equal(expectedValue, result);
        }

        [Theory]
        [InlineData(ItemConstants.AbsorbMeleeBonus)]
        [InlineData(ItemConstants.AbsorbMageBonus)]
        [InlineData(ItemConstants.AbsorbRangeBonus)]
        public void GetAbsorbBonus_ShouldReturnZero_WhenExtraDataDoesNotContainKey(int key)
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = key switch
            {
                ItemConstants.AbsorbMeleeBonus => _itemType.GetAbsorbMeleeBonus(),
                ItemConstants.AbsorbMageBonus => _itemType.GetAbsorbMageBonus(),
                ItemConstants.AbsorbRangeBonus => _itemType.GetAbsorbRangeBonus(),
                _ => -1
            };

            // Assert
            Assert.Equal(0, result);
        }

        [Theory]
        [InlineData(ItemConstants.StrengthBonus, 100, 10)]
        [InlineData(ItemConstants.RangedStrengthBonus, 200, 20)]
        public void GetStrengthBonus_ShouldReturnDividedValue_WhenExtraDataContainsKey(int key, int value, int expectedValue)
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { key, value } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = key switch
            {
                ItemConstants.StrengthBonus => _itemType.GetStrengthBonus(),
                ItemConstants.RangedStrengthBonus => _itemType.GetRangedStrengthBonus(),
                _ => -1
            };

            // Assert
            Assert.Equal(expectedValue, result);
        }

        [Theory]
        [InlineData(ItemConstants.StrengthBonus)]
        [InlineData(ItemConstants.RangedStrengthBonus)]
        public void GetStrengthBonus_ShouldReturnZero_WhenExtraDataDoesNotContainKey(int key)
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = key switch
            {
                ItemConstants.StrengthBonus => _itemType.GetStrengthBonus(),
                ItemConstants.RangedStrengthBonus => _itemType.GetRangedStrengthBonus(),
                _ => -1
            };

            // Assert
            Assert.Equal(0, result);
        }

        [Fact]
        public void GetMagicDamage_ShouldReturnValue_WhenExtraDataContainsKey()
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.MagicDamage, 15 } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetMagicDamage();

            // Assert
            Assert.Equal(15, result);
        }

        [Fact]
        public void GetMagicDamage_ShouldReturnZero_WhenExtraDataDoesNotContainKey()
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetMagicDamage();

            // Assert
            Assert.Equal(0, result);
        }

        [Fact]
        public void GetPrayerBonus_ShouldReturnValue_WhenExtraDataContainsKey()
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.PrayerBonus, 5 } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetPrayerBonus();

            // Assert
            Assert.Equal(5, result);
        }

        [Fact]
        public void GetPrayerBonus_ShouldReturnZero_WhenExtraDataDoesNotContainKey()
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetPrayerBonus();

            // Assert
            Assert.Equal(0, result);
        }

        [Fact]
        public void GetWeaponType_ShouldReturnValue_WhenExtraDataContainsKey()
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.WeaponType, 7 } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetWeaponType();

            // Assert
            Assert.Equal(7, result);
        }

        [Fact]
        public void GetWeaponType_ShouldReturnZero_WhenExtraDataDoesNotContainKey()
        {
            // Arrange
            var extraData = new Dictionary<int, object>();
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetWeaponType();

            // Assert
            Assert.Equal(0, result);
        }

        [Theory]
        [InlineData(0, new[] { 3, 3, 3, -1 })]
        [InlineData(1, new[] { 3, 3, 3, -1 })]
        [InlineData(2, new[] { 2, 2, 3, 2 })]
        [InlineData(13, new[] { 4, 4, 4, -1 })]
        [InlineData(27, new[] { 2, 1, 3, -1 })]
        [InlineData(28, new[] { 3, 3, 3, -1 })] // Default case
        public void GetAttackBonusTypes_ShouldReturnCorrectArray_ForWeaponType(int weaponType, int[] expected)
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.WeaponType, weaponType } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetAttackBonusTypes();

            // Assert
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(0, new[] { 1, 2, 3, -1 })]
        [InlineData(1, new[] { 1, 2, 3, -1 })]
        [InlineData(2, new[] { 1, 2, 2, 3 })]
        [InlineData(13, new[] { 5, 6, 7, -1 })]
        [InlineData(27, new[] { 4, 4, 4, -1 })]
        [InlineData(28, new[] { 1, 2, 3, -1 })] // Default case
        public void GetAttackStylesTypes_ShouldReturnCorrectArray_ForWeaponType(int weaponType, int[] expected)
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.WeaponType, weaponType } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetAttackStylesTypes();

            // Assert
            Assert.Equal(expected, result);
        }

        [Fact]
        public void GetEquipmentRequirements_ShouldReturnRequirements_WhenDataExists()
        {
            // Arrange
            var extraData = new Dictionary<int, object>
            {
                { 749, 0 }, { 750, 99 }, // Skill 0, level 99
                { 751, 1 }, { 752, 80 }  // Skill 1, level 80
            };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetEquipmentRequirements();

            // Assert
            Assert.Equal(2, result.Count);
            Assert.Equal(99, result[0]);
            Assert.Equal(80, result[1]);
        }

        [Fact]
        public void GetEquipmentRequirements_ShouldReturnMaxedRequirement_WhenDataExists()
        {
            // Arrange
            var extraData = new Dictionary<int, object>
            {
                { ItemConstants.MaxedSkillRequirement, 5 } // Maxed skill 5
            };
            _itemType.Id.Returns(1); // Not 19709
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetEquipmentRequirements();

            // Assert
            Assert.Single(result);
            Assert.Equal(99, result[5]);
        }

        [Fact]
        public void GetEquipmentRequirements_ShouldReturn120_ForSpecificItemId()
        {
            // Arrange
            var extraData = new Dictionary<int, object>
            {
                { ItemConstants.MaxedSkillRequirement, 5 }
            };
            _itemType.Id.Returns(19709);
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetEquipmentRequirements();

            // Assert
            Assert.Single(result);
            Assert.Equal(120, result[5]);
        }

        [Fact]
        public void GetEquipmentRequirements_ShouldReturnEmpty_WhenNoDataExists()
        {
            // Arrange
            _itemType.ExtraData.Returns(new Dictionary<int, object>());

            // Act
            var result = _itemType.GetEquipmentRequirements();

            // Assert
            Assert.Empty(result);
        }

        [Fact]
        public void IsNoted_ShouldReturnTrue_WhenNoted()
        {
            // Arrange
            _itemType.NoteId.Returns(1);
            _itemType.NoteTemplateId.Returns(1);

            // Act
            var result = _itemType.IsNoted();

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void IsNoted_ShouldReturnFalse_WhenNotNoted()
        {
            // Arrange
            _itemType.NoteId.Returns(-1);
            _itemType.NoteTemplateId.Returns(-1);

            // Act
            var result = _itemType.IsNoted();

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void IsStackable_ShouldReturnTrue_WhenStackableTypeIsOne()
        {
            // Arrange
            _itemType.StackableType.Returns(1);

            // Act
            var result = _itemType.IsStackable();

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void IsStackable_ShouldReturnTrue_WhenNoted()
        {
            // Arrange
            _itemType.StackableType.Returns(0);
            _itemType.NoteId.Returns(1);
            _itemType.NoteTemplateId.Returns(1);

            // Act
            var result = _itemType.IsStackable();

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void IsStackable_ShouldReturnFalse_WhenNotStackableOrNoted()
        {
            // Arrange
            _itemType.StackableType.Returns(0);
            _itemType.NoteId.Returns(-1);
            _itemType.NoteTemplateId.Returns(-1);

            // Act
            var result = _itemType.IsStackable();

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void HasWearModel_ShouldReturnTrue_WhenMaleModelExists()
        {
            // Arrange
            _itemType.MaleWornModelId1.Returns(1);

            // Act
            var result = _itemType.HasWearModel();

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void HasWearModel_ShouldReturnTrue_WhenFemaleModelExists()
        {
            // Arrange
            _itemType.MaleWornModelId1.Returns(-1);
            _itemType.FemaleWornModelId1.Returns(1);

            // Act
            var result = _itemType.HasWearModel();

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void HasWearModel_ShouldReturnFalse_WhenNoModelExists()
        {
            // Arrange
            _itemType.MaleWornModelId1.Returns(-1);
            _itemType.FemaleWornModelId1.Returns(-1);

            // Act
            var result = _itemType.HasWearModel();

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void GetDegradeType_ShouldReturnValue_WhenExtraDataContainsKey()
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.DegradeType, (int)DegradeType.DestroyItem } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetDegradeType();

            // Assert
            Assert.Equal(DegradeType.DestroyItem, result);
        }

        [Fact]
        public void GetDegradeType_ShouldReturnDefault_WhenExtraDataDoesNotContainKey()
        {
            // Arrange
            _itemType.ExtraData.Returns(new Dictionary<int, object>());

            // Act
            var result = _itemType.GetDegradeType();

            // Assert
            Assert.Equal(DegradeType.DropItem, result);
        }

        [Fact]
        public void GetRenderAnimationId_ShouldReturnValue_WhenExtraDataContainsKey()
        {
            // Arrange
            var extraData = new Dictionary<int, object> { { ItemConstants.RenderAnimationId, 123 } };
            _itemType.ExtraData.Returns(extraData);

            // Act
            var result = _itemType.GetRenderAnimationId();

            // Assert
            Assert.Equal(123, result);
        }

        [Fact]
        public void GetRenderAnimationId_ShouldReturnNegativeOne_WhenExtraDataDoesNotContainKey()
        {
            // Arrange
            _itemType.ExtraData.Returns(new Dictionary<int, object>());

            // Act
            var result = _itemType.GetRenderAnimationId();

            // Assert
            Assert.Equal(-1, result);
        }

        [Fact]
        public void HasDestroyOption_ShouldReturnTrue_WhenOptionExists()
        {
            // Arrange
            _itemType.InventoryOptions.Returns(new[] { "Wield", "Destroy", "Drop" });

            // Act
            var result = _itemType.HasDestroyOption();

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void HasDestroyOption_ShouldReturnFalse_WhenOptionDoesNotExist()
        {
            // Arrange
            _itemType.InventoryOptions.Returns(new[] { "Wield", "Drop" });

            // Act
            var result = _itemType.HasDestroyOption();

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void HasDestroyOption_ShouldReturnFalse_WhenOptionsAreNull()
        {
            // Arrange
            _itemType.InventoryOptions.Returns(new[] { "Wield", null, "Drop" });

            // Act
            var result = _itemType.HasDestroyOption();

            // Assert
            Assert.False(result);
        }
    }
}