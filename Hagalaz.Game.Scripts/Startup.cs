using Hagalaz.Game.Abstractions.Features;
using Hagalaz.Game.Abstractions.Features.States;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Scripts;
using Hagalaz.Game.Scripts.Commands;
using Hagalaz.Game.Scripts.Extensions;
using Hagalaz.Game.Scripts.Minigames.DuelArena;
using Hagalaz.Game.Scripts.Model.Creatures.Characters;
using Hagalaz.Game.Scripts.Minigames.Godwars.NPCs;
using Hagalaz.Game.Scripts.Model.Creatures.Npcs;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Model.Items;
using Hagalaz.Game.Scripts.Model.Maps;

using Hagalaz.Game.Scripts.Model.Widgets;
using Hagalaz.Game.Scripts.Providers;
using Hagalaz.Game.Scripts.Skills.Combat.Ranged.Crossbows;
using Hagalaz.Game.Scripts.Skills.Combat.Ranged.Throwing;
using Hagalaz.Game.Scripts.Skills.Cooking;
using Hagalaz.Game.Scripts.Skills.Construction;
using Hagalaz.Game.Scripts.Skills.Crafting;
using Hagalaz.Game.Scripts.Skills.Farming;
using Hagalaz.Game.Scripts.Skills.Fishing;
using Hagalaz.Game.Scripts.Skills.Agility;
using Hagalaz.Game.Scripts.Skills.Agility.Courses.Gnome;
using Hagalaz.Game.Scripts.Skills.Fletching;
using Hagalaz.Game.Scripts.Skills.Herblore.Herbs;
using Hagalaz.Game.Scripts.Skills.Herblore.Potions;
using Hagalaz.Game.Scripts.Skills.Magic.MiscSpells;
using Hagalaz.Game.Scripts.Skills.Smithing;
using Hagalaz.Game.Scripts.Skills.Summoning;
using Hagalaz.Game.Scripts.Skills.Woodcutting;

namespace Hagalaz.Game.Scripts
{
    public class Startup : IPluginStartup
    {
        public void Configure(IServiceCollection services)
        {
            // services
            services.AddSingleton<IDefaultFamiliarScriptProvider, DefaultFamiliarScriptProvider>();
            services.AddSingleton<IDefaultNpcScriptProvider, DefaultNpcScriptProvider>();
            services.AddSingleton<IDefaultCharacterNpcScriptProvider, DefaultCharacterNpcScriptProvider>();
            services.AddScoped<DefaultCharacterNpcScript>();
            services.AddSingleton<IDefaultGameObjectScriptProvider, DefaultGameObjectScriptProvider>();
            services.AddScoped<DefaultGameObjectScript>();
            services.AddSingleton<IDefaultAreaScriptProvider, DefaultAreaScriptProvider>();
            services.AddScoped<DefaultAreaScript>();
            services.AddSingleton<IDefaultEquipmentScriptProvider, DefaultEquipmentScriptProvider>();
            services.AddScoped<DefaultEquipmentScript>();
            services.AddSingleton<IDefaultItemScriptProvider, DefaultItemScriptProvider>();
            services.AddScoped<DefaultItemScript>();
                                services.AddSingleton<IDefaultWidgetScriptProvider, DefaultWidgetScriptProvider>();
            services.AddScoped<DefaultWidgetScript>();

            services.AddSingleton<IHerbloreSkillService, HerbloreSkillService>();
            services.AddSingleton<IPotionSkillService, PotionSkillService>();
            services.AddSingleton<IFishingSkillService, FishingSkillService>();
            services.AddSingleton<ISummoningSkillService, SummoningSkillService>();
            services.AddSingleton<IWoodcuttingSkillService, WoodcuttingSkillService>();
            services.AddSingleton<ICraftingSkillService, CraftingSkillService>();
            services.AddSingleton<IConstructionSkillService, ConstructionSkillService>();
            services.AddSingleton(ConstructionRevision742.House);
            services.AddSingleton<IConstructionGameplayContentValidator, ConstructionGameplayContentValidator>();
            services.AddSingleton<IFarmingSkillService, FarmingSkillService>();
            services.AddSingleton<IFletchingSkillService, FletchingSkillService>();
            services.AddSingleton<IAgilityCourse, GnomeBasicCourse>();
            services.AddSingleton<IAgilityCourse, GnomeAdvancedCourse>();
            services.AddSingleton<IAgilitySkillService, AgilitySkillService>();

            services.AddSingleton<INpcAttackService, NpcAttackService>();
            services.AddSingleton<IAviansieFlightRule, AviansieFlightRule>();
            services.AddSingleton<IThrowingLogicService, ThrowingLogicService>();
            services.AddSingleton<ICrossbowLogicService, CrossbowLogicService>();

            services.AddTransient<IBonesToPeaches, BonesToPeaches>();
            services.AddTransient<IBonesToBananas, BonesToBananas>();
            services.AddTransient<IHighLevelAlchemy, HighLevelAlchemy>();
            services.AddTransient<ILowLevelAlchemy, LowLevelAlchemy>();

            services.AddTransient<JewelryTask>();
            services.AddTransient<LeatherTask>();
            services.AddTransient<ForgeTask>();
            services.AddTransient<CookingTask>();
            services.AddTransient<WaterContainerFiller>();
            services.AddTransient<KitchenSupplies>();
            services.AddTransient<HouseTea>();
            services.AddTransient<HouseConstructionInteraction>();
            services.AddTransient<HouseConstructionMenu>();
            services.AddTransient<SmeltTask>();
            services.AddTransient<CutGemTask>();
            services.AddTransient<SilverTask>();
            services.AddTransient<SpinTask>();
            services.AddTransient<CleanHerbTask>();
            
            services.AddScriptStates();

            // commands
            services.AddSingleton<IGameCommandPrompt, GameCommandPrompt>();
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IGameCommand>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            // items
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IItemScript>().Where(type => !type.IsAssignableFrom(typeof(DefaultItemScript))))
                .AsSelfWithInterfaces()
                .WithTransientLifetime());

            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IItemScriptFactory>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            // equipment
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IEquipmentScript>().Where(type => !type.IsAssignableFrom(typeof(DefaultEquipmentScript))))
                .AsSelfWithInterfaces()
                .WithTransientLifetime());

            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IEquipmentScriptFactory>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            // npcs
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<INpcScriptFactory>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IFamiliarScriptFactory>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            // game objects
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IGameObjectScript>().Where(type => !type.IsAssignableFrom(typeof(DefaultGameObjectScript))))
                .AsSelfWithInterfaces()
                .WithTransientLifetime());

            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IGameObjectScriptFactory>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            // character npc scripts
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<ICharacterNpcScript>().Where(type => !type.IsAssignableFrom(typeof(DefaultCharacterNpcScript))))
                .AsSelfWithInterfaces()
                .WithTransientLifetime());

            services.Scan(scan => scan.FromAssemblyOf<ICharacterNpcScriptFactory>()
                .AddClasses(classes => classes.AssignableTo<ICharacterNpcScriptFactory>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            // character scripts
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<ICharacterScript>()
                    .Where(type => !type.IsAssignableFrom(typeof(IDefaultCharacterScript)) && !type.IsAssignableFrom(typeof(DuelArenaCombatScript))))
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            // area
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IAreaScript>().Where(type => !type.IsAssignableFrom(typeof(DefaultAreaScript))))
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IAreaScriptFactory>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            // state
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IState>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());

            // widgets
            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IWidgetScript>())
                .AsSelfWithInterfaces()
                .WithTransientLifetime());

            services.Scan(scan => scan.FromAssemblyOf<Startup>()
                .AddClasses(classes => classes.AssignableTo<IWidgetScriptFactory>())
                .AsSelfWithInterfaces()
                .WithScopedLifetime());
        }
    }
}
