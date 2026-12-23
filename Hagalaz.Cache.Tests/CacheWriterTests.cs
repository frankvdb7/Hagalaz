using NSubstitute;
using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Abstractions.Model;
using Hagalaz.Cache.Logic;
using Xunit;

namespace Hagalaz.Cache.Tests
{
    public class CacheWriterTests
    {
        private readonly IFileStore _fileStore;
        private readonly IReferenceTableProvider _referenceTableProvider;
        private readonly IContainerDecoder _containerDecoder;
        private readonly IReferenceTableCodec _referenceTableCodec;
        private readonly CacheWriter _cacheWriter;

        public CacheWriterTests()
        {
            _fileStore = Substitute.For<IFileStore>();
            _referenceTableProvider = Substitute.For<IReferenceTableProvider>();
            _containerDecoder = Substitute.For<IContainerDecoder>();
            _referenceTableCodec = Substitute.For<IReferenceTableCodec>();
            _cacheWriter = new CacheWriter(_fileStore, _referenceTableProvider, _containerDecoder, _referenceTableCodec);
        }

        [Fact]
        public void Write_ShouldWriteToStore()
        {
            // Arrange
            var container = Substitute.For<IContainer>();
            container.Encode(false).Returns(new byte[0]);
            var referenceTable = Substitute.For<IReferenceTable>();
            referenceTable.GetEntry(1).Returns(Substitute.For<IReferenceTableEntry>());
            _referenceTableCodec.Encode(referenceTable).Returns(_ => new MemoryStream());
            _referenceTableProvider.ReadReferenceTable(1).Returns(referenceTable);

            var oldContainer = Substitute.For<IContainer>();
            oldContainer.CompressionType.Returns(CompressionType.None);
            _fileStore.Read(255, 1).Returns(_ => new MemoryStream());
            _containerDecoder.Decode(Arg.Any<MemoryStream>()).Returns(oldContainer);

            // Act
            _cacheWriter.Write(1, 1, container);

            // Assert
            _fileStore.Received(1).Write(1, 1, Arg.Any<MemoryStream>());
        }
    }
}
