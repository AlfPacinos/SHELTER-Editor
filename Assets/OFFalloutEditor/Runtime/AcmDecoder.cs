using System;

namespace OFFalloutEditor
{
    // Ported to C# from libacm, https://github.com/markokr/libacm
    // Copyright (c) 2004-2010, Marko Kreen
    // Permission to use, copy, modify, and/or distribute this software for any purpose with or without fee is hereby granted,
    // provided that the above copyright notice and this permission notice appear in all copies.
    // THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED
    // WARRANTIES OF MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT, INDIRECT, OR
    // CONSEQUENTIAL DAMAGES OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT,
    // NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

    /// <summary>Decodes Interplay ACM audio (Fallout music) into PCM floats.</summary>
    public static partial class AcmDecoder
    {
        private const int ACM_BUFLEN = 64 * 1024;
        private const int MAX_BLOCK_LEN = 1024 * 1024;
        private const int ACM_EXPECTED_EOF = -99;
        private const int ACM_ERR_READ_ERR = -4;
        private const int ACM_ERR_NOT_ACM = -3;
        private const int ACM_ERR_CORRUPT = -6;
        private const int ACM_ERR_UNEXPECTED_EOF = -7;
        private const int ACM_ERR_BADFMT = -5;
        private const uint WAVC_ID = 0x564157;

        private class AcmEx : Exception { public int Code; public AcmEx(int c) { Code = c; } }

        private sealed class Dec
        {
            public byte[] data;
            public byte[] buf = new byte[ACM_BUFLEN];
            public uint buf_max = ACM_BUFLEN;
            public uint buf_size;
            public uint buf_pos;
            public uint bit_avail;
            public uint bit_data;
            public uint buf_start_ofs;
            public bool file_eof;
            public int data_len;

            public uint total_values;
            public uint info_channels;
            public uint info_rate;
            public uint acm_level;
            public uint acm_rows;
            public uint acm_cols;
            public uint wrapbuf_len;
            public uint block_len;
            public bool wavc_file;

            public int[] block;
            public int[] wrapbuf;
            public int[] ampbuf;

            public bool block_ready;
            public uint stream_pos;
            public uint block_pos;

            public int acm_level_int { get { return (int)acm_level; } }
        }

        public static bool TryDecode(byte[] data, out float[] samples,
            out int channels, out int sampleRate)
        {
            samples = null; channels = 0; sampleRate = 0;
            if (data == null || data.Length < 14) return false;
            Dec d = new Dec();
            d.data = data;
            d.data_len = data.Length;
            if (!Open(d, -1)) return false;
            channels = (int)d.info_channels;
            sampleRate = (int)d.info_rate;
            int totalWords = (int)d.total_values;
            byte[] pcm = new byte[totalWords * 2];
            int pos = 0;
            while (pos < pcm.Length)
            {
                int got = Read(d, pcm, pos, pcm.Length - pos);
                if (got <= 0) break;
                pos += got;
            }
            int n = pos / 2;
            samples = new float[n];
            for (int i = 0; i < n; i++)
            {
                short v = (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8));
                samples[i] = v / 32768f;
            }
            return n > 0;
        }

        private static bool Open(Dec d, int forceChans)
        {
            try { ReadHeader(d); }
            catch (AcmEx) { return false; }
            if (forceChans > 0) d.info_channels = (uint)forceChans;
            else if (forceChans == -1 && !d.wavc_file && d.info_channels < 2)
                d.info_channels = 2;

            d.acm_cols = 1u << (int)d.acm_level;
            d.wrapbuf_len = 2 * d.acm_cols - 2;
            d.block_len = d.acm_rows * d.acm_cols;
            if (d.wrapbuf_len == 0 || d.acm_rows == 0) return false;
            if (d.block_len > MAX_BLOCK_LEN) return false;

            d.block = new int[d.block_len];
            d.wrapbuf = new int[d.wrapbuf_len];
            d.ampbuf = new int[0x10000];
            for (int i = 0; i < d.wrapbuf_len; i++) d.wrapbuf[i] = 0;
            d.block_ready = false;
            d.stream_pos = 0;
            d.block_pos = 0;
            return true;
        }

        private static void ReadHeader(Dec d)
        {
            uint tmp;
            tmp = (uint)GetBits(d, 24);
            if (tmp == WAVC_ID)
            {
                tmp = (uint)GetBits(d, 8);
                if (tmp != 0x43) throw new AcmEx(ACM_ERR_NOT_ACM);
                ReadWavcHeader(d);
                tmp = (uint)GetBits(d, 24);
            }
            if (tmp != 0x032897) throw new AcmEx(ACM_ERR_NOT_ACM);
            // acm_id
            d.acm_level = 0; // placeholder
            uint version = (uint)GetBits(d, 8);
            if (version != 1) throw new AcmEx(ACM_ERR_NOT_ACM);
            d.total_values = (uint)GetBits(d, 16);
            tmp = (uint)GetBits(d, 16);
            d.total_values += tmp << 16;
            if (d.total_values == 0) throw new AcmEx(ACM_ERR_NOT_ACM);
            d.info_channels = (uint)GetBits(d, 16);
            if (d.info_channels < 1 || d.info_channels > 2)
                throw new AcmEx(ACM_ERR_NOT_ACM);
            d.info_rate = (uint)GetBits(d, 16);
            if (d.info_rate < 4096) throw new AcmEx(ACM_ERR_NOT_ACM);
            d.acm_level = (uint)GetBits(d, 4);
            d.acm_rows = (uint)GetBits(d, 12);
            if (d.acm_rows == 0) throw new AcmEx(ACM_ERR_NOT_ACM);
        }

        private static void ReadWavcHeader(Dec d)
        {
            ushort[] b = new ushort[12];
            for (int i = 0; i < 12; i++) b[i] = (ushort)GetBits(d, 16);
            if (b[0] != 0x3156 || b[1] != 0x302E)
                throw new AcmEx(ACM_ERR_NOT_ACM);
            if (b[6] != 28) throw new AcmEx(ACM_ERR_NOT_ACM);
            d.wavc_file = true;
        }

        private static int LoadBuf(Dec d)
        {
            if (d.file_eof) return 0;
            d.buf_start_ofs += d.buf_size;
            int res;
            uint off = d.buf_start_ofs;
            int avail = d.data.Length - (int)off;
            if (avail <= 0)
            {
                res = 0;
            }
            else
            {
                int toRead = Math.Min((int)d.buf_max, avail);
                Array.Copy(d.data, (int)off, d.buf, 0, toRead);
                res = toRead;
            }
            if (res < 0) return ACM_ERR_READ_ERR;
            if (res == 0)
            {
                d.file_eof = true;
                d.buf[0] = 0;
                d.buf_size = 1;
            }
            else
            {
                d.buf_size = (uint)res;
            }
            d.buf_pos = 0;
            return 0;
        }

        private static int LoadBits(Dec d)
        {
            int err;
            uint data = 0, got = 0;
            uint rem = d.buf_size - d.buf_pos;
            if (rem == 1) { data = d.buf[d.buf_pos]; got = 8; }
            else if (rem == 2)
            {
                data = d.buf[d.buf_pos] + ((uint)d.buf[d.buf_pos + 1] << 8);
                got = 16;
            }
            else if (rem == 3)
            {
                data = d.buf[d.buf_pos] + ((uint)d.buf[d.buf_pos + 1] << 8)
                    + ((uint)d.buf[d.buf_pos + 2] << 16);
                got = 24;
            }
            else { data = 0; got = 0; }

            err = LoadBuf(d);
            if (err < 0) return err;
            while (got < 32)
            {
                if (d.buf_size - d.buf_pos == 0) break;
                data |= (uint)d.buf[d.buf_pos] << (int)got;
                got += 8;
                d.buf_pos++;
            }
            d.bit_data = data;
            d.bit_avail = got;
            return 0;
        }

        private static int GetBitsReload(Dec d, int bits)
        {
            uint data = d.bit_data;
            int got = (int)d.bit_avail;
            bits -= got;
            uint b_data; uint b_avail;
            if (d.buf_size - d.buf_pos >= 4)
            {
                int p = (int)d.buf_pos;
                d.buf_pos += 4;
                b_data = d.buf[p] + ((uint)d.buf[p + 1] << 8)
                    + ((uint)d.buf[p + 2] << 16) + ((uint)d.buf[p + 3] << 24);
                b_avail = 32;
            }
            else
            {
                int err = LoadBits(d);
                if (err < 0) return err;
                if (d.bit_avail < (uint)bits) return ACM_ERR_UNEXPECTED_EOF;
                b_data = d.bit_data;
                b_avail = d.bit_avail;
            }
            data |= (b_data & ((1u << bits) - 1)) << got;
            d.bit_data = b_data >> bits;
            d.bit_avail = b_avail - (uint)bits;
            return (int)data;
        }

        private static int GetBits(Dec d, int bits)
        {
            int tmp;
            if (d.bit_avail >= (uint)bits)
            {
                tmp = (int)(d.bit_data & ((1u << bits) - 1));
                d.bit_data >>= bits;
                d.bit_avail -= (uint)bits;
            }
            else
            {
                tmp = GetBitsReload(d, bits);
            }
            if (tmp < 0) throw new AcmEx(tmp);
            return tmp;
        }

        private static int GetBitsExpectEof(Dec d, int bits)
        {
            int tmp;
            if (d.bit_avail >= (uint)bits)
            {
                tmp = (int)(d.bit_data & ((1u << bits) - 1));
                d.bit_data >>= bits;
                d.bit_avail -= (uint)bits;
            }
            else
            {
                tmp = GetBitsReload(d, bits);
            }
            if (tmp < 0)
            {
                if (tmp == ACM_ERR_UNEXPECTED_EOF)
                    throw new AcmEx(ACM_EXPECTED_EOF);
                throw new AcmEx(tmp);
            }
            return tmp;
        }

        private static void SetPos(Dec d, uint r, uint col, int idx)
        {
            uint pos = (r << (int)d.acm_level) + col;
            d.block[pos] = d.ampbuf[0x8000 + idx];
        }

    }
}
