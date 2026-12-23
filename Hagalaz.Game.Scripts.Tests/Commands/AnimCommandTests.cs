using Hagalaz.Game.Abstractions.Authorization;
using Hagalaz.Game.Abstractions.Builders.Animation;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Scripts.Commands;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Commands
{
    [TestClass]
    public class AnimCommandTests
    {
        private IAnimationBuilder _animationBuilder = null!;
        private IAnimationId _animationId = null!;
        private IAnimationOptional _animationOptional = null!;
        private IAnimation _animation = null!;
        private AnimCommand _animCommand = null!;

        [TestInitialize]
        public void Setup()
        {
            _animationBuilder = Substitute.For<IAnimationBuilder>();
            _animationId = Substitute.For<IAnimationId>();
            _animationOptional = Substitute.For<IAnimationOptional>();
            _animation = Substitute.For<IAnimation>();

            _animCommand = new AnimCommand(_animationBuilder);

            _animationBuilder.Create().Returns(_animationId);
            _animationId.WithId(Arg.Any<int>()).Returns(_animationOptional);
            _animationOptional.WithDelay(Arg.Any<int>()).Returns(_animationOptional);
            _animationOptional.Build().Returns(_animation);
        }

        [TestMethod]
        public void Name_ShouldReturnCorrectName()
        {
            // Assert
            Assert.AreEqual("anim", _animCommand.Name);
        }

        [TestMethod]
        public void Permission_ShouldReturnCorrectPermission()
        {
            // Assert
            Assert.AreEqual(Permission.SystemAdministrator, _animCommand.Permission);
        }

        [TestMethod]
        public async Task Execute_WithId_ShouldQueueAnimationWithCorrectIdAndZeroDelay()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            var args = new GameCommandArgs(character, new[] { "anim", "123" });

            // Act
            await _animCommand.Execute(args);

            // Assert
            _animationId.Received(1).WithId(123);
            _animationOptional.Received(1).WithDelay(0);
            character.Received(1).QueueAnimation(_animation);
        }

        [TestMethod]
        public async Task Execute_WithIdAndDelay_ShouldQueueAnimationWithCorrectIdAndDelay()
        {
            // Arrange
            var character = Substitute.For<ICharacter>();
            var args = new GameCommandArgs(character, new[] { "anim", "123", "45" });

            // Act
            await _animCommand.Execute(args);

            // Assert
            _animationId.Received(1).WithId(123);
            _animationOptional.Received(1).WithDelay(45);
            character.Received(1).QueueAnimation(_animation);
        }
    }
}