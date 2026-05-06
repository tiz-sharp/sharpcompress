using System;
using System.Collections.Generic;
using System.IO;
using SharpCompress.Common.Tar.Headers;
using SharpCompress.IO;

namespace SharpCompress.Common.Tar;

internal static partial class TarHeaderFactory
{
    internal static IEnumerable<TarHeader?> ReadHeader(
        StreamingMode mode,
        Stream stream,
        IArchiveEncoding archiveEncoding
    )
    {
        while (true)
        {
            TarHeader? header = null;
            try
            {
                var reader = new BinaryReader(stream, archiveEncoding.Default, leaveOpen: false);
                header = new TarHeader(archiveEncoding);

                if (!header.Read(reader))
                {
                    yield break;
                }
                switch (mode)
                {
                    case StreamingMode.Seekable:
                        {
                            header.DataStartPosition = stream.Position;

                            //skip to nearest 512
                            stream.Position += PadTo512(header.Size);
                        }
                        break;
                    case StreamingMode.Streaming:
                        {
                            // Read entry data eagerly so the underlying stream advances
                            // to the next TAR header position. The buffered data is stored
                            // in a MemoryStream-backed TarReadOnlySubStream for lazy access.
                            var buffer = new byte[header.Size];
                            var totalRead = 0;
                            while (totalRead < header.Size)
                            {
                                var read = stream.Read(buffer, totalRead, (int)Math.Min(header.Size - totalRead, int.MaxValue));
                                if (read == 0)
                                {
                                    break;
                                }
                                totalRead += read;
                            }
                            var bufferedStream = new MemoryStream(buffer, 0, totalRead);
                            header.PackedStream = new TarReadOnlySubStream(bufferedStream, totalRead, false);
                            // Skip padding to 512-byte boundary
                            var padding = (512 - (totalRead % 512)) % 512;
                            if (padding > 0)
                            {
                                var padBuf = new byte[padding];
                                stream.Read(padBuf, 0, padding);
                            }
                        }
                        break;
                    default:
                    {
                        throw new InvalidFormatException("Invalid StreamingMode");
                    }
                }
            }
            catch
            {
                header = null;
            }
            yield return header;
        }
    }

    // Async methods moved to TarHeaderFactory.Async.cs

    private static long PadTo512(long size)
    {
        var zeros = (int)(size % 512);
        if (zeros == 0)
        {
            return size;
        }
        return 512 - zeros + size;
    }
}
