using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Logic.Codecs;
using Hagalaz.Cache.Types;
using Xunit;

namespace Hagalaz.Cache.Tests
{
    public class SpriteTypeCodecTests
    {
        private static int Argb(byte r, byte g, byte b, byte a = 255) => SpriteFrame.PackArgb(r, g, b, a);

        private static SpriteType CreateSprite(int id, int width, int height, params int[][] framePixels)
        {
            var frames = framePixels.Select(pixels => SpriteFrame.FromOwnedBuffer(width, height, pixels)).ToArray();
            return new SpriteType(id, width, height, frames);
        }

        [Fact]
        public void Encode_Decode_RoundTrip_ShouldRestoreSameData()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(1, 1, 1, [Argb(255, 0, 0)]);

            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(originalSprite.Frames[0][0, 0], decodedSprite.Frames[0][0, 0]);
        }

        [Fact]
        public void Encode_Decode_MultiFrame_ShouldRestoreAllFrames()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(
                1,
                2,
                1,
                [Argb(255, 0, 0), Argb(0, 255, 0)],
                [Argb(0, 0, 255), Argb(255, 255, 0)]);

            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(originalSprite.Frames.Count, decodedSprite.Frames.Count);
            Assert.Equal(originalSprite.Frames[0][0, 0], decodedSprite.Frames[0][0, 0]);
            Assert.Equal(originalSprite.Frames[0][1, 0], decodedSprite.Frames[0][1, 0]);
            Assert.Equal(originalSprite.Frames[1][0, 0], decodedSprite.Frames[1][0, 0]);
            Assert.Equal(originalSprite.Frames[1][1, 0], decodedSprite.Frames[1][1, 0]);
        }

        [Fact]
        public void Encode_Decode_WithAlpha_ShouldRestoreAlpha()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(1, 1, 1, [Argb(255, 0, 0, 128)]);

            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(originalSprite.Frames[0][0, 0], decodedSprite.Frames[0][0, 0]);
            Assert.Equal(128, decodedSprite.Frames[0][0, 0] >>> 24);
        }

        [Fact]
        public void Encode_Decode_OpaqueBlack_ShouldRemainBlackWithoutAlphaPlane()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(1, 1, 1, [Argb(0, 0, 0, 255)]);

            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(Argb(0, 0, 0, 255), decodedSprite.Frames[0][0, 0]);
        }

        [Fact]
        public void Encode_Decode_BlackWithTransparencyAndPartialAlpha_ShouldPreservePixels()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(1, 3, 1, [Argb(0, 0, 0, 128), Argb(0, 0, 0, 0), Argb(0, 0, 0, 255)]);

            var decodedSprite = RoundTrip(codec, originalSprite);

            for (var x = 0; x < originalSprite.Width; x++)
            {
                Assert.Equal(originalSprite.Frames[0][x, 0], decodedSprite.Frames[0][x, 0]);
            }
        }

        [Fact]
        public void Encode_Decode_AnimatedBlackPixels_ShouldPreserveColorAndAlphaInEveryFrame()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(
                1,
                3,
                1,
                [Argb(0, 0, 0, 255), Argb(0, 0, 0, 0), Argb(0, 0, 0, 255)],
                [Argb(0, 0, 0, 128), Argb(0, 0, 0, 0), Argb(0, 0, 0, 255)]);

            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(2, decodedSprite.Frames.Count);
            for (var frameIndex = 0; frameIndex < originalSprite.Frames.Count; frameIndex++)
            {
                for (var x = 0; x < originalSprite.Width; x++)
                {
                    Assert.Equal(originalSprite.Frames[frameIndex][x, 0], decodedSprite.Frames[frameIndex][x, 0]);
                }
            }
        }

        [Fact]
        public void Encode_Decode_FullyTransparentRgbWithoutAlphaPlane_ShouldRemainTransparent()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(1, 3, 1, [Argb(255, 0, 0, 255), Argb(255, 0, 255, 0), Argb(0, 255, 0, 255)]);

            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(0, decodedSprite.Frames[0][1, 0]);
        }

        [Fact]
        public void Encode_Decode_FullyTransparentFrame_ShouldRoundTripAsTransparentCanvas()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = new SpriteType(1, 4, 3);

            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(4, decodedSprite.Width);
            Assert.Equal(3, decodedSprite.Height);
            Assert.Single(decodedSprite.Frames);
            Assert.All(decodedSprite.Frames[0].Pixels.ToArray(), pixel => Assert.Equal(0, pixel));
        }

        [Fact]
        public void Encode_Decode_AnimatedFramesWithTransparentRgbAndAlphaVariants_ShouldPreserveVisiblePixels()
        {
            var codec = new SpriteTypeCodec();
            var first = new int[257];
            var second = new int[257];
            for (var x = 0; x < 257; x++)
            {
                first[x] = x switch
                {
                    0 => Argb(20, 40, 60, 255),
                    1 => Argb(255, 0, 255, 0),
                    _ => Argb(20, 40, 60, (byte)(x - 1))
                };

                second[x] = x switch
                {
                    0 => Argb(20, 40, 60, 255),
                    1 => Argb(255, 0, 255, 0),
                    _ => Argb(20, 40, 60, (byte)(257 - x))
                };
            }

            var originalSprite = CreateSprite(1, 257, 1, first, second);
            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(2, decodedSprite.Frames.Count);
            for (var frameIndex = 0; frameIndex < originalSprite.Frames.Count; frameIndex++)
            {
                for (var x = 0; x < originalSprite.Width; x++)
                {
                    var expected = originalSprite.Frames[frameIndex][x, 0];
                    var actual = decodedSprite.Frames[frameIndex][x, 0];
                    if ((expected >>> 24) == 0)
                    {
                        Assert.Equal(0, actual);
                    }
                    else
                    {
                        Assert.Equal(expected, actual);
                    }
                }
            }
        }

        [Fact]
        public void Encode_Decode_DifferentDimensions_ShouldRestoreCorrectly()
        {
            var codec = new SpriteTypeCodec();
            var pixels = new int[10 * 20];
            pixels[10 * 10 + 5] = Argb(128, 0, 128);
            var originalSprite = CreateSprite(1, 10, 20, pixels);

            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(originalSprite.Width, decodedSprite.Width);
            Assert.Equal(originalSprite.Height, decodedSprite.Height);
            Assert.Equal(originalSprite.Frames[0][5, 10], decodedSprite.Frames[0][5, 10]);
        }

        [Fact]
        public void Encode_Decode_WithOffset_ShouldRestoreCorrectly()
        {
            var codec = new SpriteTypeCodec();
            var pixels = new int[20 * 20];
            pixels[8 * 20 + 5] = Argb(255, 0, 0);
            pixels[8 * 20 + 6] = Argb(255, 0, 0);
            pixels[9 * 20 + 5] = Argb(255, 0, 0);
            pixels[9 * 20 + 6] = Argb(255, 0, 0);
            var originalSprite = CreateSprite(1, 20, 20, pixels);

            var decodedSprite = RoundTrip(codec, originalSprite);

            Assert.Equal(originalSprite.Width, decodedSprite.Width);
            Assert.Equal(originalSprite.Height, decodedSprite.Height);
            Assert.Equal(Argb(255, 0, 0), decodedSprite.Frames[0][5, 8]);
            Assert.Equal(Argb(255, 0, 0), decodedSprite.Frames[0][6, 8]);
            Assert.Equal(Argb(255, 0, 0), decodedSprite.Frames[0][5, 9]);
            Assert.Equal(Argb(255, 0, 0), decodedSprite.Frames[0][6, 9]);
            Assert.Equal(0, decodedSprite.Frames[0][0, 0]);
        }

        [Fact]
        public void Decode_InvalidPaletteIndex_Throws()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(1, 1, 1, [Argb(255, 0, 0)]);
            using var encoded = codec.Encode(originalSprite);
            var corruptData = encoded.ToArray();
            corruptData[1] = byte.MaxValue;
            using var corruptStream = new MemoryStream(corruptData);

            Assert.Throws<IndexOutOfRangeException>(() => codec.Decode(1, corruptStream));
        }

        [Fact]
        public void Decode_HorizontalAlphaPixels_PreservesPixelOrder()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(
                1,
                2,
                2,
                [Argb(255, 0, 0, 64), Argb(0, 0, 255, 192), Argb(0, 255, 0, 128), Argb(255, 255, 0, 255)]);

            using var encoded = codec.Encode(originalSprite);
            var horizontalData = encoded.ToArray();
            horizontalData[0] = (byte)SpriteType.Flags.Alpha;
            (horizontalData[2], horizontalData[3]) = (horizontalData[3], horizontalData[2]);
            (horizontalData[6], horizontalData[7]) = (horizontalData[7], horizontalData[6]);
            using var horizontalStream = new MemoryStream(horizontalData);

            var decodedSprite = (SpriteType)codec.Decode(originalSprite.Id, horizontalStream);

            for (var y = 0; y < 2; y++)
            {
                for (var x = 0; x < 2; x++)
                {
                    Assert.Equal(originalSprite.Frames[0][x, y], decodedSprite.Frames[0][x, y]);
                }
            }
        }

        [Fact]
        public void Decode_HorizontalNonAlphaPixels_PreservesPixelOrder()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(
                1,
                2,
                2,
                [Argb(255, 0, 0), Argb(0, 0, 255), Argb(0, 255, 0), Argb(255, 255, 0)]);

            using var encoded = codec.Encode(originalSprite);
            var horizontalData = encoded.ToArray();
            horizontalData[0] = 0;
            (horizontalData[2], horizontalData[3]) = (horizontalData[3], horizontalData[2]);
            using var horizontalStream = new MemoryStream(horizontalData);

            var decodedSprite = (SpriteType)codec.Decode(originalSprite.Id, horizontalStream);

            for (var y = 0; y < 2; y++)
            {
                for (var x = 0; x < 2; x++)
                {
                    Assert.Equal(originalSprite.Frames[0][x, y], decodedSprite.Frames[0][x, y]);
                }
            }
        }

        [Fact]
        public void Decode_TruncatedStream_ThrowsInvalidDataException()
        {
            var codec = new SpriteTypeCodec();
            using var shortStream = new MemoryStream([1, 2, 3]);

            Assert.Throws<InvalidDataException>(() => codec.Decode(1, shortStream));
        }

        [Fact]
        public void Decode_SubRectangleOutOfBounds_ThrowsInvalidDataException()
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = CreateSprite(1, 2, 2, [Argb(255, 0, 0), 0, 0, 0]);
            using var encoded = codec.Encode(originalSprite);
            var corruptData = encoded.ToArray();
            // Frame offsetY is at length - 2 (frameCount) - 2 (subHeight) - 2 (subWidth) - 2 (offsetY) = length - 8
            corruptData[^8] = 5;
            using var corruptStream = new MemoryStream(corruptData);

            Assert.Throws<InvalidDataException>(() => codec.Decode(1, corruptStream));
        }

        [Fact]
        public void Encode_TooManyColorsAcrossFrames_ThrowsArgumentException()
        {
            var codec = new SpriteTypeCodec();
            var first = new int[128];
            var second = new int[128];
            for (var x = 0; x < 128; x++)
            {
                first[x] = Argb((byte)x, 0, 0);
                second[x] = Argb((byte)x, 1, 0);
            }

            var sprite = CreateSprite(1, 128, 1, first, second);

            var exception = Assert.Throws<ArgumentException>(() => codec.Encode(sprite));
            Assert.Contains("255 visible RGB colors", exception.Message);
        }

        [Fact]
        public void Encode_Decode_MaximumPaletteColorCount_ShouldSucceed()
        {
            var codec = new SpriteTypeCodec();
            var pixels = new int[255];
            for (var x = 0; x < 255; x++)
            {
                pixels[x] = Argb(10, 0, (byte)x);
            }

            var originalSprite = CreateSprite(1, 255, 1, pixels);
            var decodedSprite = RoundTrip(codec, originalSprite);

            for (var x = 0; x < 255; x++)
            {
                Assert.Equal(originalSprite.Frames[0][x, 0], decodedSprite.Frames[0][x, 0]);
            }
        }

        [Theory]
        [InlineData(ushort.MaxValue, 1)]
        [InlineData(1, ushort.MaxValue)]
        public void Encode_Decode_MaximumDimensions_ShouldSucceed(int width, int height)
        {
            var codec = new SpriteTypeCodec();
            var originalSprite = new SpriteType(1, width, height);

            using var encoded = codec.Encode(originalSprite);
            var decoded = codec.Decode(originalSprite.Id, encoded);

            Assert.Equal(width, decoded.Width);
            Assert.Equal(height, decoded.Height);
        }

        [Theory]
        [InlineData(ushort.MaxValue + 1, 1)]
        [InlineData(1, ushort.MaxValue + 1)]
        public void Encode_DimensionsAboveUnsignedShort_ShouldThrow(int width, int height)
        {
            var codec = new SpriteTypeCodec();
            var sprite = new SpriteType(1, width, height);

            var exception = Assert.Throws<ArgumentOutOfRangeException>(() => codec.Encode(sprite));
            Assert.Contains("65535", exception.Message);
        }

        [Fact]
        public void SpriteFrame_SpanConstructor_CopiesInputAndPreventsAliasing()
        {
            var source = new[] { Argb(10, 20, 30) };
            var frame = new SpriteFrame(1, 1, source);
            source[0] = Argb(200, 200, 200);

            Assert.Equal(Argb(10, 20, 30), frame[0, 0]);
        }

        [Fact]
        public void SpriteFrame_FromOwnedBuffer_ReusesSuppliedArrayWithoutCopy()
        {
            var buffer = new[] { Argb(10, 20, 30), Argb(40, 50, 60) };
            var frame = SpriteFrame.FromOwnedBuffer(2, 1, buffer);

            Assert.Equal(Argb(10, 20, 30), frame[0, 0]);
            Assert.Equal(Argb(40, 50, 60), frame[1, 0]);
        }

        [Fact]
        public void ValidateFormatLimits_FrameCountAtUnsignedShortMaximum_ShouldSucceed()
        {
            SpriteTypeCodec.ValidateFormatLimits(1, 1, ushort.MaxValue);
        }

        [Fact]
        public void ValidateFormatLimits_FrameCountAboveUnsignedShort_ShouldThrow()
        {
            var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
                SpriteTypeCodec.ValidateFormatLimits(1, 1, ushort.MaxValue + 1));

            Assert.Equal("frameCount", exception.ParamName);
        }

        private static SpriteType RoundTrip(SpriteTypeCodec codec, SpriteType originalSprite)
        {
            using var encodedStream = codec.Encode(originalSprite);
            encodedStream.Position = 0;
            return (SpriteType)codec.Decode(originalSprite.Id, encodedStream);
        }
    }
}
