using Hagalaz.Game.Abstractions.Authorization;
using Hagalaz.Game.Abstractions.Builders.Teleport;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Scripts.Commands;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Commands
{
    [TestClass]
    public class TeleportCommandTests
    {
        private ITeleportBuilder _teleportBuilder = null!;
        private ITeleportType _teleportType = null!;
        private ITeleportY _teleportY = null!;
        private ITeleportOptional _teleportOptional = null!;
        private ITeleport _teleport = null!;
        private TeleportCommand _teleportCommand = null!;

        [TestInitialize]
        public void Setup()
        {
            _teleportBuilder = Substitute.For<ITeleportBuilder>();
            _teleportType = Substitute.For<ITeleportType>();
            _teleportY = Substitute.For<ITeleportY>();
            _teleportOptional = Substitute.For<ITeleportOptional>();
            _teleport = Substitute.For<ITeleport>();

            _teleportCommand = new TeleportCommand(_teleportBuilder);

            _teleportBuilder.Create().Returns(_teleportType);
            _teleportType.WithX(Arg.Any<int>()).Returns(_teleportY);
            _teleportY.WithY(Arg.Any<int>()).Returns(_teleportOptional);
            _teleportOptional.WithZ(Arg.Any<int>()).Returns(_teleportOptional);
            _teleportOptional.WithDimension(Arg.Any<int>()).Returns(_teleportOptional);
            _teleportOptional.Build().Returns(_teleport);
        }

        [TestMethod]
        public void Name_ShouldReturnCorrectName()
        {
            // Assert
            Assert.AreEqual("tele", _teleportCommand.Name);
        }

        [TestMethod]
        public void Permission_ShouldReturnCorrectPermission()
        {
            // Assert
            Assert.AreEqual(Permission.GameModerator, _teleportCommand.Permission);
        }

        [TestMethod]
        public async Task Execute_WithXY_ShouldTeleportCharacterToCorrectLocation()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            var movement = Substitute.For<IMovement>();
            var location = new Location(10, 20, 0, 0);
            character.Location.Returns(location);
            character.Movement.Returns(movement);

            var args = new GameCommandArgs(character, new[] { "123", "456" });

            // Act
            await _teleportCommand.Execute(args);

            // Assert
            _teleportType.Received(1).WithX(123);
            _teleportY.Received(1).WithY(456);
            _teleportOptional.Received(1).WithZ(0);
            _teleportOptional.Received(1).WithDimension(0);
            movement.Received(1).Teleport(_teleport);
        }

        [TestMethod]
        public async Task Execute_WithXYZ_ShouldTeleportCharacterToCorrectLocation()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            var movement = Substitute.For<IMovement>();
            var location = new Location(10, 20, 0, 0);
            character.Location.Returns(location);
            character.Movement.Returns(movement);

            var args = new GameCommandArgs(character, new[] { "123", "456", "7" });

            // Act
            await _teleportCommand.Execute(args);

            // Assert
            _teleportType.Received(1).WithX(123);
            _teleportY.Received(1).WithY(456);
            _teleportOptional.Received(1).WithZ(7);
            _teleportOptional.Received(1).WithDimension(0);
            movement.Received(1).Teleport(_teleport);
        }

        [TestMethod]
        public async Task Execute_WithXYZDim_ShouldTeleportCharacterToCorrectLocation()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            var movement = Substitute.For<IMovement>();
            var location = new Location(10, 20, 0, 0);
            character.Location.Returns(location);
            character.Movement.Returns(movement);

            var args = new GameCommandArgs(character, new[] { "123", "456", "7", "1" });

            // Act
            await _teleportCommand.Execute(args);

            // Assert
            _teleportType.Received(1).WithX(123);
            _teleportY.Received(1).WithY(456);
            _teleportOptional.Received(1).WithZ(7);
            _teleportOptional.Received(1).WithDimension(1);
            movement.Received(1).Teleport(_teleport);
        }
    }
}