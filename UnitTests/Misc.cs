using System;
using System.IO;

using BitMiracle.LibTiff.Classic;
using NUnit.Framework;

namespace UnitTests
{
    [TestFixture]
    class Misc
    {
        private static int TagToWrite = 0;

        [TestCase("StripoffsetsAboveShortMaxValue.tif")]
        public void TestStripOffsetsArePositive(string name)
        {
            string fn = Path.Combine(TestCase.Folder, name);
            using (Tiff tiff = Tiff.Open(fn, "r"))
            {
                FieldValue[] fieldValues = tiff.GetField(TiffTag.STRIPOFFSETS);
                long[] offsets = fieldValues[0].TolongArray();
                
                foreach (long offset in offsets)
                    Assert.GreaterOrEqual(offset, 0);
            }
        }

        [Test]
        public void TestReadUndefinedType()
        {
            string fn = Path.Combine(TestCase.Folder, "pc260001.tif");
            using (Tiff tiff = Tiff.Open(fn, "r"))
            {
                int customValueCount = tiff.GetTagListCount();
                Assert.AreEqual(customValueCount, 7);


                TiffTag tag = (TiffTag)tiff.GetTagListEntry(6);
                FieldValue[] fieldValues = tiff.GetField(tag);


                int actualLength = fieldValues[0].ToInt();
                byte[] actualData = fieldValues[1].GetBytes();
                string actualDataBase64 = Convert.ToBase64String(actualData);

                int expectedLength = 260;
                string expectedDataBase64 = "UHJpbnRJTQAwMjUwAAAUAAEAFAAUAAIAAQAAAAMAiAAAAAcAAAAAAAgAAAAAAAkAAAAAAAoAAAAAAAsA0AAAAAwAAAAAAA0AAAAAAA4A6AAAAAABAQAAAAEB/wAAAAIBgwAAAAMBgwAAAAQBgwAAAAUBgwAAAAYBgwAAAAcBgICAABABggAAAAkRAAAQJwAACw8AABAnAACXBQAAECcAALAIAAAQJwAAARwAABAnAABeAgAAECcAAIsAAAAQJwAAywMAABAnAADlGwAAECcAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABwAmoIFAAEAAADiAwAAnYI=";

                Assert.AreEqual(expectedLength, actualLength);
                Assert.AreEqual(expectedDataBase64, actualDataBase64);
            }
        }

        [TestCase("B00005-no-100.tif")]
        [TestCase("16-bit-4-Band.tiff")]
        public void TestReadMinMaxSampleValues(string name)
        {
            string fn = Path.Combine(TestCase.Folder, name);
            using (Tiff tiff = Tiff.Open(fn, "r"))
            {
                FieldValue[] fieldValues = tiff.GetField(TiffTag.MINSAMPLEVALUE);
                uint min = fieldValues[0].ToUInt();
                Assert.AreEqual(0, min);

                fieldValues = tiff.GetField(TiffTag.MAXSAMPLEVALUE);
                uint max = (uint)fieldValues[0].ToInt();
                Assert.AreEqual(65535, max);
            }
        }

        [Test]
        public void TestReadTileOJpeg()
        {
            string fn = Path.Combine(TestCase.Folder, "zackthecat.tif");
            using (Tiff tiff = Tiff.Open(fn, "r"))
            {
                long size = tiff.TileSize();
                byte[] buffer = new byte[size];
                int read = tiff.ReadTile(buffer, 0, 0, 0, 0, 0);
                Assert.AreNotEqual(-1, read);
            }
        }

        [Test]
        public void TestReadAndIgnoreTags()
        {
            string fn = Path.Combine(TestCase.Folder, "doc-1211625-8-1.tiff");
            using (Tiff tiff = Tiff.Open(fn, "r"))
            {
                Assert.IsNotNull(tiff);
            }
        }

        [Test]        
        public void TestReadLoopedTiff()
        {
            string fn = Path.Combine(TestCase.Folder, "loop.tif");
            using (Tiff tiff = Tiff.Open(fn, "r"))
            {
                Assert.That(() => tiff.NumberOfDirectories(),
                    Throws.Exception.TypeOf<InvalidDataException>());
            }
        }

        [Test]
        public void TestAppendedNulls()
        {
            // A test to see if nulls get appended to custom ascii tags 
            // when they don't have a valid FieldInfo object registered.
            // Contributed by Alex J. Kennedy

            int freetag = 42117;
            int freetag2 = 42118;
            string value = "abc";
            string value2 = "def";
            byte[] expectedReadValue = new byte[] { (byte)'a', (byte)'b', (byte)'c', (byte)'\0' };

            string filename = "testAppendedNulls.tif";

            // Clean
            if (File.Exists(filename))
                File.Delete(filename);

            // Create a basic tiff image
            CreateBasicTif(filename);

            // Register the new tag
            TagToWrite = freetag;
            Tiff.SetTagExtender(TagExtender);

            using (Tiff image = Tiff.Open(filename, "a"))
            {
                image.SetDirectory(0);

                // write "abc" to directory 0, tag 42117
                image.SetField((TiffTag)freetag, value);

                // save        
                image.CheckpointDirectory();
            }

            // Reset TagExtender
            Tiff.SetTagExtender(null);

            // Try to read it back in
            using (Tiff image = Tiff.Open(filename, "r"))
            {
                image.SetDirectory(0);

                FieldValue[] fv = image.GetField((TiffTag)freetag);
                Assert.AreEqual(2, fv.Length);

                // Ensure that a null was appended.
                byte[] readValue = (byte[])(fv[1].Value);
                Assert.AreEqual(4, (int)fv[0].Value);
                Assert.AreEqual(4, readValue.Length);
                Assert.AreEqual('a', readValue[0]);
                Assert.AreEqual('b', readValue[1]);
                Assert.AreEqual('c', readValue[2]);
                Assert.AreEqual('\0', readValue[3]);
            }

            // Now write a different tag to see if it appends a null char to 42117
            TagToWrite = freetag2;
            Tiff.SetTagExtender(TagExtender);

            using (Tiff image = Tiff.Open(filename, "a"))
            {
                image.SetDirectory(0);

                // write "def" to directory 0, tag 42118
                image.SetField((TiffTag)freetag2, value2);

                // save        
                image.CheckpointDirectory();
            }

            Tiff.SetTagExtender(null);

            // Read in tag 42117 to make sure it doesn't have an extra null appended
            using (Tiff image = Tiff.Open(filename, "r"))
            {
                image.SetDirectory(0);

                TiffFieldInfo tfi = image.FindFieldInfo((TiffTag)freetag, TiffType.ANY);
                TiffFieldInfo tfi2 = image.FindFieldInfo((TiffTag)freetag2, TiffType.ANY);

                FieldValue[] fv = image.GetField((TiffTag)freetag);
                Assert.AreEqual(2, fv.Length);

                // Ensure that only one null was appended.
                byte[] readValue = (byte[])(fv[1].Value);
                Assert.AreEqual(4, (int)fv[0].Value);
                Assert.AreEqual(4, readValue.Length);
                Assert.AreEqual('a', readValue[0]);
                Assert.AreEqual('b', readValue[1]);
                Assert.AreEqual('c', readValue[2]);
                Assert.AreEqual('\0', readValue[3]);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        public void TestReadBigEndianBigTiff(int pages)
        {
            const int width = 4;
            const int height = 5;
            const int rowsPerStrip = 2;

            string filename = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".tif");
            try
            {
                File.WriteAllBytes(filename, CreateBigEndianBigTiff(pages, width, height, rowsPerStrip));

                using (Tiff tiff = Tiff.Open(filename, "r"))
                {
                    Assert.That(tiff, Is.Not.Null);
                    Assert.That(tiff.NumberOfDirectories(), Is.EqualTo(pages));

                    for (int page = 0; page < pages; page++)
                    {
                        Assert.That(tiff.SetDirectory((short)page), Is.True);
                        Assert.That(tiff.GetField(TiffTag.IMAGEWIDTH)[0].ToInt(), Is.EqualTo(width));
                        Assert.That(tiff.GetField(TiffTag.IMAGELENGTH)[0].ToInt(), Is.EqualTo(height));

                        FieldValue[] pageNumber = tiff.GetField(TiffTag.PAGENUMBER);
                        Assert.That(pageNumber[0].ToInt(), Is.EqualTo(page + 3));
                        Assert.That(pageNumber[1].ToInt(), Is.EqualTo(9));

                        byte[] actual = new byte[width];
                        for (int row = 0; row < height; row++)
                        {
                            Assert.That(tiff.ReadScanline(actual, row), Is.True);

                            byte[] expected = new byte[width];
                            for (int x = 0; x < width; x++)
                                expected[x] = (byte)(page * 50 + row * width + x);

                            Assert.That(actual, Is.EqualTo(expected));
                        }
                    }
                }
            }
            finally
            {
                if (File.Exists(filename))
                    File.Delete(filename);
            }
        }

        // Helper methods

        // Builds a big-endian BigTIFF file (byte order mark "MM", version 43) with 'pages'
        // 8-bit grayscale images stored as uncompressed strips. The strip offsets are LONG8
        // values stored after the directory. The strip byte counts are SHORT values that fit
        // in the entry itself.
        private static byte[] CreateBigEndianBigTiff(int pages, int width, int height, int rowsPerStrip)
        {
            const int entryCount = 10;
            const int ifdSize = 8 + entryCount * 20 + 8;
            const int headerSize = 16;
            int stripCount = (height + rowsPerStrip - 1) / rowsPerStrip;
            int offsetsSize = stripCount * 8;
            int pageSize = ifdSize + offsetsSize + width * height;

            using (MemoryStream file = new MemoryStream())
            {
                WriteBigEndian(file, 0x4D4D, 2);
                WriteBigEndian(file, 43, 2);
                WriteBigEndian(file, 8, 2);
                WriteBigEndian(file, 0, 2);
                WriteBigEndian(file, headerSize, 8);

                for (int page = 0; page < pages; page++)
                {
                    int ifdOffset = headerSize + page * pageSize;
                    Assert.That(file.Position, Is.EqualTo(ifdOffset));

                    int[] stripByteCounts = new int[stripCount];
                    for (int strip = 0; strip < stripCount; strip++)
                        stripByteCounts[strip] = Math.Min(rowsPerStrip, height - strip * rowsPerStrip) * width;

                    WriteBigEndian(file, entryCount, 8);
                    WriteBigTiffEntry(file, (int)TiffTag.IMAGEWIDTH, TiffType.LONG, width);
                    WriteBigTiffEntry(file, (int)TiffTag.IMAGELENGTH, TiffType.LONG, height);
                    WriteBigTiffEntry(file, (int)TiffTag.BITSPERSAMPLE, TiffType.SHORT, 8);
                    WriteBigTiffEntry(file, (int)TiffTag.COMPRESSION, TiffType.SHORT, (int)Compression.NONE);
                    WriteBigTiffEntry(file, (int)TiffTag.PHOTOMETRIC, TiffType.SHORT, (int)Photometric.MINISBLACK);

                    // The offsets array follows the directory.
                    WriteBigEndian(file, (int)TiffTag.STRIPOFFSETS, 2);
                    WriteBigEndian(file, (int)TiffType.LONG8, 2);
                    WriteBigEndian(file, stripCount, 8);
                    WriteBigEndian(file, ifdOffset + ifdSize, 8);

                    WriteBigTiffEntry(file, (int)TiffTag.SAMPLESPERPIXEL, TiffType.SHORT, 1);
                    WriteBigTiffEntry(file, (int)TiffTag.ROWSPERSTRIP, TiffType.LONG, rowsPerStrip);
                    WriteBigTiffEntry(file, (int)TiffTag.STRIPBYTECOUNTS, TiffType.SHORT, stripByteCounts);
                    WriteBigTiffEntry(file, (int)TiffTag.PAGENUMBER, TiffType.SHORT, page + 3, 9);

                    bool hasNextPage = page < pages - 1;
                    WriteBigEndian(file, hasNextPage ? ifdOffset + pageSize : 0, 8);

                    int stripOffset = ifdOffset + ifdSize + offsetsSize;
                    foreach (int byteCount in stripByteCounts)
                    {
                        WriteBigEndian(file, stripOffset, 8);
                        stripOffset += byteCount;
                    }

                    for (int i = 0; i < width * height; i++)
                        file.WriteByte((byte)(page * 50 + i));
                }

                return file.ToArray();
            }
        }

        private static void WriteBigTiffEntry(Stream stream, int tag, TiffType type, params int[] values)
        {
            WriteBigEndian(stream, tag, 2);
            WriteBigEndian(stream, (int)type, 2);
            WriteBigEndian(stream, values.Length, 8);

            // The values are stored left-justified in the 8-byte value field.
            int valueSize = type == TiffType.SHORT ? 2 : 4;
            foreach (int value in values)
                WriteBigEndian(stream, value, valueSize);

            for (int i = values.Length * valueSize; i < 8; i++)
                stream.WriteByte(0);
        }

        private static void WriteBigEndian(Stream stream, long value, int size)
        {
            for (int i = size - 1; i >= 0; i--)
                stream.WriteByte((byte)(value >> (8 * i)));
        }

        private static void TagExtender(Tiff tif)
        {
            TiffFieldInfo[] tiffFieldInfo = new TiffFieldInfo[1];
            tiffFieldInfo[0] = new TiffFieldInfo((TiffTag)TagToWrite, -1, -1, TiffType.ASCII, FieldBit.Custom, true, false, "Tag." + TagToWrite);

            tif.MergeFieldInfo(tiffFieldInfo, tiffFieldInfo.Length);
        }

        private static void CreateBasicTif(string filename)
        {
            // Open the file
            using (Tiff tiffImage = Tiff.Open(filename, "w"))
            {
                if (tiffImage == null)
                    throw new Exception("Could not create " + filename);

                int len = 128;

                // Basic params
                tiffImage.SetField(TiffTag.SAMPLEFORMAT, SampleFormat.IEEEFP);
                tiffImage.SetField(TiffTag.IMAGEWIDTH, len);
                tiffImage.SetField(TiffTag.IMAGELENGTH, len);
                tiffImage.SetField(TiffTag.TILEWIDTH, len);
                tiffImage.SetField(TiffTag.TILELENGTH, len);
                tiffImage.SetField(TiffTag.SAMPLESPERPIXEL, 1);
                tiffImage.SetField(TiffTag.BITSPERSAMPLE, 32);
                tiffImage.SetField(TiffTag.PLANARCONFIG, PlanarConfig.CONTIG);
                tiffImage.SetField(TiffTag.ORIENTATION, Orientation.TOPLEFT);
                tiffImage.SetField(TiffTag.PHOTOMETRIC, Photometric.MINISBLACK);
                tiffImage.SetField(TiffTag.COMPRESSION, Compression.ADOBE_DEFLATE);
                tiffImage.SetField(TiffTag.FILLORDER, FillOrder.MSB2LSB);

                // write tile
                float[,] arr = new float[len, len];
                for (int i = 0; i < len; i++)
                    for (int j = 0; j < len; j++)
                        arr[i, j] = i + j;

                byte[] byteData = new byte[arr.Length * sizeof(float)];
                Buffer.BlockCopy(arr, 0, byteData, 0, byteData.Length);

                tiffImage.WriteEncodedTile(0, byteData, byteData.Length);
            }
        }
    }
}
