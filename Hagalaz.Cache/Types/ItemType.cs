using System.Collections.Generic;
using Hagalaz.Cache.Abstractions.Model;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Logic;

namespace Hagalaz.Cache.Types
{
    /// <summary>
    /// Represents the implementation of an item type definition.
    /// </summary>
    public class ItemType : IItemType
    {
        public IReadOnlyDictionary<int, object>? ExtraData { get; set; }
        internal byte[][]? PreservedOpcodes { get; set; }
        public int Id { get; }
        public int InterfaceModelId { get; set; }
        public string Name { get; set; }
        public int ModelZoom { get; set; }
        public int ModelRotation1 { get; set; }
        public int ModelRotation2 { get; set; }
        public int ModelOffset1 { get; set; }
        public int ModelOffset2 { get; set; }
        public int StackableType { get; set; }
        public int Value { get; set; }
        public bool MembersOnly { get; set; }
        public int MaleWornModelId1 { get; set; }
        public int MaleWornModelId2 { get; set; }
        public int FemaleWornModelId1 { get; set; }
        public int FemaleWornModelId2 { get; set; }
        public string?[] GroundOptions { get; set; }
        public string?[] InventoryOptions { get; set; }
        public int[]? OriginalModelColors { get; set; }
        public int[]? ModifiedModelColors { get; set; }
        public int[]? OriginalTextureColors { get; set; }
        public int[]? ModifiedTextureColors { get; set; }
        public sbyte[]? UnknownArray1 { get; set; }
        public int[]? QuestIDs { get; set; }
        public bool Unnoted { get; set; }
        public int MaleWornModelId3 { get; set; }
        public int FemaleWornModelId3 { get; set; }
        public int MultiStackSize { get; set; }
        public int MaleHeadModel { get; set; }
        public int FemaleHeadModel { get; set; }
        public int MaleHeadModel2 { get; set; }
        public int FemaleHeadModel2 { get; set; }
        public int Zan2D { get; set; }
        public int UnknownInt6 { get; set; }
        public int NoteId { get; set; }
        public int NoteTemplateId { get; set; }
        public int[]? StackIds { get; set; }
        public int[]? StackAmounts { get; set; }
        public int ScaleX { get; set; }
        public int ScaleY { get; set; }
        public int ScaleZ { get; set; }
        public int Ambient { get; set; }
        public int Contrast { get; set; }
        public int TeamId { get; set; }
        public int LendId { get; set; }
        public int LendTemplateId { get; set; }
        public int MaleWearXOffset { get; set; }
        public int MaleWearYOffset { get; set; }
        public int MaleWearZOffset { get; set; }
        public int FemaleWearXOffset { get; set; }
        public int FemaleWearYOffset { get; set; }
        public int FemaleWearZOffset { get; set; }
        public int UnknownInt18 { get; set; }
        public int UnknownInt19 { get; set; }
        public int UnknownInt20 { get; set; }
        public int UnknownInt21 { get; set; }
        public int UnknownInt22 { get; set; }
        public int UnknownInt23 { get; set; }
        public int UnknownInt24 { get; set; }
        public int UnknownInt25 { get; set; }
        public int PickSizeShift { get; set; }
        public int BoughtItemId { get; set; }
        public int BoughtTemplateId { get; set; }
        public sbyte EquipSlot { get; set; }
        public sbyte EquipType { get; set; }
        public sbyte SomeEquipInt { get; set; }
        public bool Noted => ItemTypeLogic.IsNoted(this);
        public bool Stackable => ItemTypeLogic.IsStackable(this);
        public bool HasWearModel => ItemTypeLogic.HasWearModel(this);
        public DegradeType DegradeType => ItemTypeLogic.GetDegradeType(this);
        public int RenderAnimationId => ItemTypeLogic.GetRenderAnimationId(this);
        public bool HasDestroyOption => ItemTypeLogic.HasDestroyOption(this);

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemType"/> class.
        /// </summary>
        /// <param name="id">The item ID.</param>
        public ItemType(int id)
        {
            Id = id;
            GroundOptions = [null, null, "take", null, null];
            InventoryOptions = [null, null, null, null, "drop"];
            Name = "null";
            MaleWornModelId1 = -1;
            FemaleWornModelId1 = -1;
            MaleWornModelId2 = -1;
            FemaleWornModelId2 = -1;
            ModelZoom = 2000;
            LendId = -1;
            LendTemplateId = -1;
            NoteId = -1;
            NoteTemplateId = -1;
            BoughtItemId = -1;
            BoughtTemplateId = -1;
            ScaleX = 128;
            ScaleY = 128;
            ScaleZ = 128;
            Value = 1;
            MaleWornModelId3 = -1;
            FemaleWornModelId3 = -1;
            EquipSlot = -1;
            EquipType = -1;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemType"/> class copied from an existing item type.
        /// </summary>
        /// <param name="source">The source item type to copy from.</param>
        protected ItemType(IItemType source)
            : this(source.Id)
        {
            ExtraData = source.ExtraData;
            InterfaceModelId = source.InterfaceModelId;
            Name = source.Name;
            ModelZoom = source.ModelZoom;
            ModelRotation1 = source.ModelRotation1;
            ModelRotation2 = source.ModelRotation2;
            ModelOffset1 = source.ModelOffset1;
            ModelOffset2 = source.ModelOffset2;
            StackableType = source.StackableType;
            Value = source.Value;
            MembersOnly = source.MembersOnly;
            MaleWornModelId1 = source.MaleWornModelId1;
            MaleWornModelId2 = source.MaleWornModelId2;
            FemaleWornModelId1 = source.FemaleWornModelId1;
            FemaleWornModelId2 = source.FemaleWornModelId2;
            GroundOptions = source.GroundOptions;
            InventoryOptions = source.InventoryOptions;
            OriginalModelColors = source.OriginalModelColors;
            ModifiedModelColors = source.ModifiedModelColors;
            OriginalTextureColors = source.OriginalTextureColors;
            ModifiedTextureColors = source.ModifiedTextureColors;
            UnknownArray1 = source.UnknownArray1;
            MaleWornModelId3 = source.MaleWornModelId3;
            FemaleWornModelId3 = source.FemaleWornModelId3;
            MaleHeadModel = source.MaleHeadModel;
            FemaleHeadModel = source.FemaleHeadModel;
            MaleHeadModel2 = source.MaleHeadModel2;
            FemaleHeadModel2 = source.FemaleHeadModel2;
            Zan2D = source.Zan2D;
            NoteId = source.NoteId;
            NoteTemplateId = source.NoteTemplateId;
            TeamId = source.TeamId;
            LendId = source.LendId;
            LendTemplateId = source.LendTemplateId;
            MaleWearXOffset = source.MaleWearXOffset;
            MaleWearYOffset = source.MaleWearYOffset;
            MaleWearZOffset = source.MaleWearZOffset;
            FemaleWearXOffset = source.FemaleWearXOffset;
            FemaleWearYOffset = source.FemaleWearYOffset;
            FemaleWearZOffset = source.FemaleWearZOffset;
            BoughtItemId = source.BoughtItemId;
            BoughtTemplateId = source.BoughtTemplateId;
            EquipSlot = source.EquipSlot;
            EquipType = source.EquipType;

            if (source is ItemType concrete)
            {
                PreservedOpcodes = concrete.PreservedOpcodes;
                QuestIDs = concrete.QuestIDs;
                Unnoted = concrete.Unnoted;
                MultiStackSize = concrete.MultiStackSize;
                UnknownInt6 = concrete.UnknownInt6;
                StackIds = concrete.StackIds;
                StackAmounts = concrete.StackAmounts;
                ScaleX = concrete.ScaleX;
                ScaleY = concrete.ScaleY;
                ScaleZ = concrete.ScaleZ;
                Ambient = concrete.Ambient;
                Contrast = concrete.Contrast;
                UnknownInt18 = concrete.UnknownInt18;
                UnknownInt19 = concrete.UnknownInt19;
                UnknownInt20 = concrete.UnknownInt20;
                UnknownInt21 = concrete.UnknownInt21;
                UnknownInt22 = concrete.UnknownInt22;
                UnknownInt23 = concrete.UnknownInt23;
                UnknownInt24 = concrete.UnknownInt24;
                UnknownInt25 = concrete.UnknownInt25;
                PickSizeShift = concrete.PickSizeShift;
                SomeEquipInt = concrete.SomeEquipInt;
            }
        }

        /// <inheritdoc />
        public void MakeNote(IItemType item, IItemType template)
        {
            // Set properties from the original item
            MembersOnly = item.MembersOnly;
            Value = item.Value;
            Name = item.Name;
            StackableType = 1;

            // Set properties from the template
            InterfaceModelId = template.InterfaceModelId;
            ModelZoom = template.ModelZoom;
            ModelRotation1 = template.ModelRotation1;
            ModelRotation2 = template.ModelRotation2;
            ModelOffset1 = template.ModelOffset1;
            ModelOffset2 = template.ModelOffset2;
            Zan2D = template.Zan2D;

            OriginalModelColors = template.OriginalModelColors;
            ModifiedModelColors = template.ModifiedModelColors;
            OriginalTextureColors = template.OriginalTextureColors;
            ModifiedTextureColors = template.ModifiedTextureColors;
        }
        /// <inheritdoc />
        public void MakeLend(IItemType item, IItemType template)
        {
            // Set properties from the original item
            MaleWornModelId1 = item.MaleWornModelId1;
            MaleWornModelId2 = item.MaleWornModelId2;
            MaleWornModelId3 = item.MaleWornModelId3;
            FemaleWornModelId1 = item.FemaleWornModelId1;
            FemaleWornModelId2 = item.FemaleWornModelId2;
            FemaleWornModelId3 = item.FemaleWornModelId3;
            MaleHeadModel = item.MaleHeadModel;
            MaleHeadModel2 = item.MaleHeadModel2;
            FemaleHeadModel = item.FemaleHeadModel;
            FemaleHeadModel2 = item.FemaleHeadModel2;
            MaleWearXOffset = item.MaleWearXOffset;
            MaleWearYOffset = item.MaleWearYOffset;
            MaleWearZOffset = item.MaleWearZOffset;
            FemaleWearXOffset = item.FemaleWearXOffset;
            FemaleWearYOffset = item.FemaleWearYOffset;
            FemaleWearZOffset = item.FemaleWearZOffset;
            EquipSlot = item.EquipSlot;
            EquipType = item.EquipType;
            GroundOptions = item.GroundOptions;
            UnknownArray1 = item.UnknownArray1;
            TeamId = item.TeamId;
            ExtraData = item.ExtraData;
            MembersOnly = item.MembersOnly;
            Name = item.Name;
            Value = 0;

            // Set properties from the template
            InterfaceModelId = template.InterfaceModelId;
            ModelZoom = template.ModelZoom;
            ModelRotation1 = template.ModelRotation1;
            ModelRotation2 = template.ModelRotation2;
            ModelOffset1 = template.ModelOffset1;
            ModelOffset2 = template.ModelOffset2;
            Zan2D = template.Zan2D;

            // Set colors and textures from the item
            OriginalModelColors = item.OriginalModelColors;
            ModifiedModelColors = item.ModifiedModelColors;
            OriginalTextureColors = item.OriginalTextureColors;
            ModifiedTextureColors = item.ModifiedTextureColors;

            // Set inventory options
            InventoryOptions = new string[5];
            if (item.InventoryOptions != null)
            {
                for (int i = 0; i < 4; i++)
                    InventoryOptions[i] = item.InventoryOptions[i];
            }
            InventoryOptions[4] = "Discard";
        }

        /// <inheritdoc />
        public void MakeBought(IItemType item, IItemType template)
        {
            // Set properties from the original item
            MaleWornModelId1 = item.MaleWornModelId1;
            MaleWornModelId2 = item.MaleWornModelId2;
            MaleWornModelId3 = item.MaleWornModelId3;
            FemaleWornModelId1 = item.FemaleWornModelId1;
            FemaleWornModelId2 = item.FemaleWornModelId2;
            FemaleWornModelId3 = item.FemaleWornModelId3;
            MaleHeadModel = item.MaleHeadModel;
            MaleHeadModel2 = item.MaleHeadModel2;
            FemaleHeadModel = item.FemaleHeadModel;
            FemaleHeadModel2 = item.FemaleHeadModel2;
            MaleWearXOffset = item.MaleWearXOffset;
            MaleWearYOffset = item.MaleWearYOffset;
            MaleWearZOffset = item.MaleWearZOffset;
            FemaleWearXOffset = item.FemaleWearXOffset;
            FemaleWearYOffset = item.FemaleWearYOffset;
            FemaleWearZOffset = item.FemaleWearZOffset;
            EquipSlot = item.EquipSlot;
            EquipType = item.EquipType;
            GroundOptions = item.GroundOptions;
            UnknownArray1 = item.UnknownArray1;
            TeamId = item.TeamId;
            ExtraData = item.ExtraData;
            MembersOnly = item.MembersOnly;
            Name = item.Name;
            StackableType = item.StackableType;
            Value = 0;

            // Set properties from the template
            InterfaceModelId = template.InterfaceModelId;
            ModelZoom = template.ModelZoom;
            ModelRotation1 = template.ModelRotation1;
            ModelRotation2 = template.ModelRotation2;
            ModelOffset1 = template.ModelOffset1;
            ModelOffset2 = template.ModelOffset2;
            Zan2D = template.Zan2D;

            // Set colors and textures from the item
            OriginalModelColors = item.OriginalModelColors;
            ModifiedModelColors = item.ModifiedModelColors;
            OriginalTextureColors = item.OriginalTextureColors;
            ModifiedTextureColors = item.ModifiedTextureColors;

            // Set inventory options
            InventoryOptions = new string[5];
            if (item.InventoryOptions != null)
            {
                for (int i = 0; i < 4; i++)
                    InventoryOptions[i] = item.InventoryOptions[i];
            }
            InventoryOptions[4] = "Discard";
        }

    }
}