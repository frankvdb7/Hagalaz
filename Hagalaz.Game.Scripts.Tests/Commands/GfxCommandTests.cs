using Hagalaz.Game.Abstractions.Authorization;
using Hagalaz.Game.Abstractions.Builders.Region;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Maps.Updates;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Scripts.Commands;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Commands
{
    [TestClass]
    public class GfxCommandTests
    {
        private IRegionUpdateBuilder _regionUpdateBuilder = null!;
        private IRegionUpdateLocation _regionUpdateLocation = null!;
        private IRegionUpdateOptional _regionUpdateOptional = null!;
        private IRegionUpdateBuild _regionUpdateBuild = null!;
        private IRegionPartUpdate _regionPartUpdate = null!;
        private IMapRegionService _mapRegionService = null!;
        private IServiceProvider _serviceProvider = null!;
        private GfxCommand _gfxCommand = null!;

        [TestInitialize]
        public void Setup()
        {
            _regionUpdateBuilder = Substitute.For<IRegionUpdateBuilder>();
            _regionUpdateLocation = Substitute.For<IRegionUpdateLocation>();
            _regionUpdateOptional = Substitute.For<IRegionUpdateOptional>();
            _regionUpdateBuild = Substitute.For<IRegionUpdateBuild>();
            _regionPartUpdate = Substitute.For<IRegionPartUpdate>();
            _mapRegionService = Substitute.For<IMapRegionService>();
            _serviceProvider = Substitute.For<IServiceProvider>();
            _serviceProvider.GetService(typeof(IMapRegionService)).Returns(_mapRegionService);

            _gfxCommand = new GfxCommand(_regionUpdateBuilder);

            _regionUpdateBuilder.Create().Returns(_regionUpdateLocation);
            _regionUpdateLocation.WithLocation(Arg.Any<ILocation>()).Returns(_regionUpdateOptional);
            _regionUpdateOptional.WithGraphic(Arg.Any<IGraphic>()).Returns(_regionUpdateBuild);
            _regionUpdateBuild.Build().Returns(_regionPartUpdate);
        }

        [TestMethod]
        public void Name_ShouldReturnCorrectName()
        {
            // Assert
            Assert.AreEqual("gfx", _gfxCommand.Name);
        }

        [TestMethod]
        public void Permission_ShouldReturnCorrectPermission()
        {
            // Assert
            Assert.AreEqual(Permission.SystemAdministrator, _gfxCommand.Permission);
        }

        [TestMethod]
        public async Task Execute_WithId_ShouldQueueUpdateWithCorrectGfx()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            var location = new Location(10, 20, 0, 0);
            character.Location.Returns(location);
            character.ServiceProvider.Returns(_serviceProvider);

            var args = new GameCommandArgs(character, new[] { "gfx", "123" });

            // Act
            await _gfxCommand.Execute(args);

            // Assert
            _regionUpdateOptional.Received(1).WithGraphic(Arg.Is<IGraphic>(g => g != null && g.Id == 123 && g.Delay == 0 && g.Height == 0));
            _mapRegionService.Received(1).QueueUpdate(_regionPartUpdate);
        }

        [TestMethod]
        public async Task Execute_WithIdAndHeight_ShouldQueueUpdateWithCorrectGfx()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            var location = new Location(10, 20, 0, 0);
            character.Location.Returns(location);
            character.ServiceProvider.Returns(_serviceProvider);

            var args = new GameCommandArgs(character, new[] { "gfx", "123", "50" });

            // Act
            await _gfxCommand.Execute(args);

            // Assert
            _regionUpdateOptional.Received(1).WithGraphic(Arg.Is<IGraphic>(g => g != null && g.Id == 123 && g.Delay == 0 && g.Height == 50));
            _mapRegionService.Received(1).QueueUpdate(_regionPartUpdate);
        }

        [TestMethod]
        public async Task Execute_WithIdHeightAndRotation_ShouldQueueUpdateWithCorrectGfx()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            var location = new Location(10, 20, 0, 0);
            character.Location.Returns(location);
            character.ServiceProvider.Returns(_serviceProvider);

            var args = new GameCommandArgs(character, new[] { "gfx", "123", "50", "2" });

            // Act
            await _gfxCommand.Execute(args);

            // Assert
            _regionUpdateOptional.Received(1).WithGraphic(Arg.Is<IGraphic>(g => g != null && g.Id == 123 && g.Delay == 0 && g.Height == 50 && g.Rotation == 2));
            _mapRegionService.Received(1).QueueUpdate(_regionPartUpdate);
        }
    }
}
