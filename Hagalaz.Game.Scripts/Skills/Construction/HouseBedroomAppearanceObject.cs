using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Widgets.CharacterDesign;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseBedroomAppearanceObject(HouseConstructionInteraction construction) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter character, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(character, Owner) is not { HotspotGroup: var group, Content.AppearanceOptions: { } options } furniture)
            return false;

        var config = Construction.Catalog.HouseContent.Features!.BedroomAppearance;
        var key = furniture.Key;
        var appearance = character.Appearance;
        var female = appearance.Female;
        var choices = new List<(string, Action)>();
        if (group == ConstructionFurnitureGroup.Wardrobe)
        {
            if (options.ShoeColours > 0)
                AddColour("Shoe colour", ColorType.FeetColor, DesignInterface.FeetColours, options.ShoeColours);
            if (options.TopColours > 0)
                AddColour("Top colour", ColorType.TorsoColor, DesignInterface.ClothColours, options.TopColours);
            if (options.LegColours > 0)
                AddColour("Leg colour", ColorType.LegColor, DesignInterface.ClothColours, options.LegColours);

            var styles = new List<(string, Action)>();
            if (options.HasHands)
                styles.Add(Style("Hand style", LookType.WristLook, female ? config.FemaleHands : config.MaleHands));
            if (options.HasSleeves)
                styles.Add(Style("Sleeve style", LookType.ArmsLook, female ? config.FemaleSleeves : config.MaleSleeves));
            if (options.HasTops)
                styles.Add(Style("Top style", LookType.TorsoLook, female ? config.FemaleTops : config.MaleTops));
            if (options.HasLegs)
                styles.Add(Style("Leg style", LookType.LegsLook, female ? config.FemaleLegs : config.MaleLegs));
            if (styles.Count > 0)
                choices.Add(("Clothing styles", () =>
                {
                    if (StillCurrent())
                        HouseConstructionMenu.OfferChoices(character, Owner, styles);
                }));
        }
        else if (group == ConstructionFurnitureGroup.Dresser)
        {
            if (!female && options.Beards == 1)
                choices.Add(("Shave", () =>
                {
                    if (StillCurrent())
                        SetLook(LookType.BeardLook, config.Beards[0]);
                }));
            else if (!female && options.Beards > 1)
                choices.Add(Style("Beard style", LookType.BeardLook, config.Beards, options.Beards));
            var hair = female ? options.FemaleHair : options.MaleHair;
            if (hair > 0)
                choices.Add(Style("Hair style", LookType.HairLook, female ? config.FemaleHair : config.MaleHair, hair));
            var colours = female ? options.FemaleHairColours : options.HairColours;
            if (colours > 0)
                AddColour("Hair colour", ColorType.HairColor, DesignInterface.HairColours, colours);
        }

        if (choices.Count == 0)
            return false;

        HouseConstructionMenu.OfferChoices(character, Owner, choices);
        return true;

        bool StillCurrent() => appearance.Female == female && Construction.FindInstalledFurniture(character, Owner)?.Key == key;

        void SetLook(LookType part, int value)
        {
            appearance.SetLook(part, value);
            appearance.DrawCharacter();
            appearance.Refresh();
        }

        (string, Action) Style(string title, LookType part, ImmutableArray<int> styles, int? count = null) =>
            (title, () => Cycle("style", styles.AsSpan(), count ?? styles.Length, () => appearance.GetLook(part), value => SetLook(part, value)));

        void AddColour(string title, ColorType part, int[] palette, int count) =>
            choices.Add((title, () => Cycle("colour", palette, count, () => appearance.GetColor(part), value => appearance.SetColor(part, value))));

        void Cycle(string label, ReadOnlySpan<int> values, int count, Func<int> read, Action<int> apply)
        {
            var pool = values[..count].ToArray();
            Offer();

            void Offer()
            {
                if (!StillCurrent())
                    return;

                HouseConstructionMenu.OfferChoices(character, Owner,
                    [($"Next {label}", () => Change(1)), ($"Previous {label}", () => Change(-1))], "Done");
            }

            void Change(int step)
            {
                if (!StillCurrent())
                    return;

                var current = Array.IndexOf(pool, read());
                if (current < 0 && step < 0)
                    current = 0;
                apply(pool[(current + step + pool.Length) % pool.Length]);
                Offer();
            }
        }
    }
}
