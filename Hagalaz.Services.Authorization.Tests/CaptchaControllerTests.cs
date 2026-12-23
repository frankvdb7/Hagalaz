using Hagalaz.Services.Authorization.Controllers;
using Hagalaz.Services.Authorization.Model;
using Hagalaz.Services.Authorization.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace Hagalaz.Services.Authorization.Tests.Controllers
{
    [TestClass]
    public class CaptchaControllerTests
    {
        private ICaptchaService _captchaService = null!;
        private CaptchaController _controller = null!;

        [TestInitialize]
        public void Initialize()
        {
            _captchaService = Substitute.For<ICaptchaService>();
            _controller = new CaptchaController(_captchaService)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext()
                }
            };
        }

        [TestMethod]
        public async Task VerifyCaptcha_WithNullRequest_ReturnsBadRequest()
        {
            // Act
            var result = await _controller.VerifyCaptcha(null!);

            // Assert
            Assert.IsInstanceOfType(result.Result, typeof(BadRequestResult));
            await _captchaService.DidNotReceive().Verify(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public void VerifyCaptcha_DoesNotRequireAntiforgeryValidation()
        {
            // Assert
            var action = typeof(CaptchaController).GetMethod(nameof(CaptchaController.VerifyCaptcha));
            Assert.IsNotNull(action);
            Assert.IsFalse(Attribute.IsDefined(action, typeof(ValidateAntiForgeryTokenAttribute), inherit: true));
        }

        [TestMethod]
        public async Task VerifyCaptcha_WithSuccessfulVerification_ForwardsTokenAndRemoteIpAndReturnsSuccess()
        {
            // Arrange
            var request = new CaptchaVerifyRequest { Token = "valid-token" };
            _controller.HttpContext.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("203.0.113.10");
            _captchaService.Verify(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
                .Returns(new HCaptchaVerifyResult { Success = true, HostName = "localhost" });

            // Act
            var result = await _controller.VerifyCaptcha(request);

            // Assert
            Assert.IsInstanceOfType(result.Result, typeof(OkObjectResult));
            var okResult = (OkObjectResult)result.Result;
            Assert.AreEqual(CaptchaVerifyResult.Success, okResult.Value);
            await _captchaService.Received(1).Verify("valid-token", "203.0.113.10", Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task VerifyCaptcha_WithRejectedVerification_ReturnsFail()
        {
            // Arrange
            var request = new CaptchaVerifyRequest { Token = "invalid-token" };
            _captchaService.Verify(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
                .Returns(new HCaptchaVerifyResult { Success = false, ErrorCodes = ["invalid-input-response"] });

            // Act
            var result = await _controller.VerifyCaptcha(request);

            // Assert
            Assert.IsInstanceOfType(result.Result, typeof(OkObjectResult));
            var okResult = (OkObjectResult)result.Result;
            Assert.AreEqual(CaptchaVerifyResult.Fail, okResult.Value);
            await _captchaService.Received(1).Verify("invalid-token", null, Arg.Any<CancellationToken>());
        }
    }
}
