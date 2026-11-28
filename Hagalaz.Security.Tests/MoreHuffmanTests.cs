using Xunit;

namespace Hagalaz.Security.Tests
{
    public class MoreHuffmanTests
    {
        [Theory]
        [InlineData("This is a simple test string.")]
        [InlineData("Another test string with different characters.")]
        [Trait("Category", "Ignored")]
        public void Decode_WithTruncatedData_ShouldNotThrowAndReturnPartialOrEmpty(string originalString)
        {
            // Arrange
            var encodedBytes = Huffman.Encode(originalString, out var messageLength);
            if (encodedBytes.Length == 0)
            {
                // Can't truncate an empty array
                return;
            }
            var truncatedData = new byte[encodedBytes.Length - 1];
            Array.Copy(encodedBytes, truncatedData, truncatedData.Length);

            using var stream = new MemoryStream(truncatedData);

            // Act
            var result = Huffman.Decode(stream, messageLength);

            // Assert
            // The result might be a partially decoded string or an empty one if truncation led to invalid sequences.
            // The main point is that it shouldn't throw an exception.
            Assert.NotNull(result);
        }

        [Fact]
        public void Decode_WithIncorrectLength_ShouldReturnPartialString()
        {
            // Arrange
            var originalString = "This is a test string.";
            var encodedBytes = Huffman.Encode(originalString, out _);
            var incorrectLength = 5;
            var expectedString = originalString.Substring(0, incorrectLength);

            // Act
            using var stream = new MemoryStream(encodedBytes);
            var decodedString = Huffman.Decode(stream, incorrectLength);

            // Assert
            Assert.Equal(expectedString, decodedString);
        }

        [Fact]
        public void Encode_WithNonAsciiCharacters_ShouldEncodeAsAsciiEquivalent()
        {
            // Arrange
            var originalString = "Hello, Wórld!";
            var expectedString = "Hello, W?rld!"; // 'ó' becomes '?'

            // Act
            var encodedBytes = Huffman.Encode(originalString, out var messageLength);
            using var stream = new MemoryStream(encodedBytes);
            var decodedString = Huffman.Decode(stream, messageLength);

            // Assert
            Assert.Equal(expectedString, decodedString);
        }

        [Fact]
        public void EncodeAndDecode_AllByteValues_ShouldSucceed()
        {
            // Arrange
            var allBytes = new byte[256];
            for (int i = 0; i < 256; i++)
            {
                allBytes[i] = (byte)i;
            }
            var originalString = System.Text.Encoding.GetEncoding("ISO-8859-1").GetString(allBytes);

            // Act
            var encodedBytes = Huffman.Encode(originalString, out var messageLength);
            using var stream = new MemoryStream(encodedBytes);
            var decodedString = Huffman.Decode(stream, messageLength);

            // Assert
            var expectedString = System.Text.Encoding.ASCII.GetString(allBytes);
            Assert.Equal(expectedString, decodedString);
        }
    }
}