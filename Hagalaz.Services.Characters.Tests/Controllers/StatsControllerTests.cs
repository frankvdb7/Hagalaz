using Hagalaz.Services.Characters.Controllers;
using Hagalaz.Services.Common.Model;
using Hagalaz.Services.Characters.Mediator.Queries;
using Hagalaz.Services.Characters.Model;
using MassTransit;
using MassTransit.Mediator;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace Hagalaz.Services.Characters.Tests.Controllers
{
    [TestClass]
    public class StatsControllerTests
    {
        private IMediator _mediator = null!;
        private IRequestClient<GetCharacterStatisticsQuery> _getCharacterStatisticsQuery = null!;
        private IRequestClient<GetAllCharacterStatisticsQuery> _getAllCharacterStatisticsQuery = null!;
        private StatsController _controller = null!;

        [TestInitialize]
        public void Initialize()
        {
            _mediator = Substitute.For<IMediator>();
            _getCharacterStatisticsQuery = Substitute.For<IRequestClient<GetCharacterStatisticsQuery>>();
            _getAllCharacterStatisticsQuery = Substitute.For<IRequestClient<GetAllCharacterStatisticsQuery>>();

            _mediator.CreateRequestClient<GetCharacterStatisticsQuery>(default)
                .Returns(_getCharacterStatisticsQuery);
            _mediator.CreateRequestClient<GetAllCharacterStatisticsQuery>(default)
                .Returns(_getAllCharacterStatisticsQuery);

            _controller = new StatsController(_mediator);
        }

        [TestMethod]
        public async Task Get_WithValidId_ReturnsOkWithMessage()
        {
            // Arrange
            var id = 1;
            var expectedResult = new GetCharacterStatisticsResult
            {
                Result = new CharacterStatisticCollectionDto
                {
                    DisplayName = "TestPlayer",
                    Statistics = []
                }
            };
            var response = Substitute.For<Response<GetCharacterStatisticsResult>>();
            response.Message.Returns(expectedResult);

            _getCharacterStatisticsQuery.GetResponse<GetCharacterStatisticsResult>(
                Arg.Is<GetCharacterStatisticsQuery>(q => q.MasterId == (uint)id), default, default)
                .Returns(response);

            // Act
            var result = await _controller.Get(id);

            // Assert
            Assert.IsInstanceOfType(result.Result, typeof(OkObjectResult));
            var okResult = (OkObjectResult)result.Result;
            Assert.AreEqual(expectedResult.Result, okResult.Value);
        }

        [TestMethod]
        public async Task Get_WithInvalidId_ReturnsNotFound()
        {
            // Arrange
            var id = 1;
            var expectedResult = new GetCharacterStatisticsResult
            {
                Result = null
            };
            var response = Substitute.For<Response<GetCharacterStatisticsResult>>();
            response.Message.Returns(expectedResult);

            _getCharacterStatisticsQuery.GetResponse<GetCharacterStatisticsResult>(
                Arg.Is<GetCharacterStatisticsQuery>(q => q.MasterId == (uint)id), default, default)
                .Returns(response);

            // Act
            var result = await _controller.Get(id);

            // Assert
            Assert.IsInstanceOfType(result.Result, typeof(NotFoundResult));
        }

        [TestMethod]
        public async Task GetAll_ReturnsOkWithMessage()
        {
            // Arrange
            var request = new GetAllCharacterStatisticsRequest(
                new GetAllCharacterStatisticsRequest.SortModel { Experience = SortType.Desc },
                new GetAllCharacterStatisticsRequest.FilterModel
                {
                    Page = 1,
                    Limit = 10,
                    Type = CharacterStatisticType.Overall
                }
            );
            var expectedResult = new GetAllCharacterStatisticsResult
            {
                Results = [],
                MetaData = new PagingMetaDataModel(0, 1, 10)
            };
            var response = Substitute.For<Response<GetAllCharacterStatisticsResult>>();
            response.Message.Returns(expectedResult);

            _getAllCharacterStatisticsQuery.GetResponse<GetAllCharacterStatisticsResult>(
                Arg.Is<GetAllCharacterStatisticsQuery>(q => q.Sort != null && q.Sort.Experience == SortType.Desc), default, default)
                .Returns(response);

            // Act
            var result = await _controller.GetAll(request);

            // Assert
            Assert.IsInstanceOfType(result.Result, typeof(OkObjectResult));
            var okResult = (OkObjectResult)result.Result;
            Assert.AreEqual(expectedResult, okResult.Value);
        }

        [TestMethod]
        public async Task GetAll_WithNullRequest_ReturnsBadRequest()
        {
            // Act
            var result = await _controller.GetAll(null!);

            // Assert
            Assert.IsInstanceOfType(result.Result, typeof(BadRequestResult));
        }

        [TestMethod]
        public void SortModel_Experience_CanBeSet()
        {
            // Arrange
            var sortModel = new GetAllCharacterStatisticsRequest.SortModel
            {
                Experience = SortType.Desc
            };

            // Assert
            Assert.AreEqual(SortType.Desc, sortModel.Experience);
        }
    }
}
