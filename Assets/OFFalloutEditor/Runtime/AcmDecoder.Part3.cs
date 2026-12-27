using System;

namespace OFFalloutEditor
{
    public static partial class AcmDecoder
    {
        private static int FillBlock(Dec d)
        {
            for (uint i = 0; i < d.acm_cols; i++)
            {
                int ind;
                try { ind = GetBitsExpectEof(d, 5); }
                catch (AcmEx e) { return e.Code; }
                try { Filler(d, ind, i); }
                catch (AcmEx e) { return e.Code; }
            }
            return 1;
        }

        private static void Juggle(Dec d, int wrapStart, int blockStart,
            uint subLen, uint subCount)
        {
            int wrapIdx = wrapStart;
            int blockIdx = blockStart;
            for (uint i = 0; i < subLen; i++)
            {
                int p = blockIdx;
                int r0 = d.wrapbuf[wrapIdx];
                int r1 = d.wrapbuf[wrapIdx + 1];
                for (uint j = 0; j < subCount / 2; j++)
                {
                    int r2 = d.block[p];
                    d.block[p] = r1 * 2 + (r0 + r2);
                    p += (int)subLen;
                    int r3 = d.block[p];
                    d.block[p] = r2 * 2 - (r1 + r3);
                    p += (int)subLen;
                    r0 = r2; r1 = r3;
                }
                d.wrapbuf[wrapIdx] = r0;
                d.wrapbuf[wrapIdx + 1] = r1;
                wrapIdx += 2;
                blockIdx++;
            }
        }

        private static void JuggleBlock(Dec d)
        {
            if (d.acm_level == 0) return;
            uint step_subcount = (d.acm_level > 9) ? 1u
                : (2048u >> (int)d.acm_level) - 2;
            uint todo_count = d.acm_rows;
            int blockStart = 0;
            while (true)
            {
                int wrapIdx = 0;
                int w = wrapIdx;
                uint sub_count = step_subcount;
                if (sub_count > todo_count) sub_count = todo_count;
                uint sub_len = d.acm_cols / 2;
                sub_count *= 2;
                Juggle(d, w, blockStart, sub_len, sub_count);
                wrapIdx = w + (int)(sub_len * 2);
                int p = blockStart;
                for (uint i = 0; i < sub_count; i++)
                {
                    d.block[p]++;
                    p += (int)sub_len;
                }
                while (sub_len > 1)
                {
                    sub_len /= 2;
                    sub_count *= 2;
                    Juggle(d, wrapIdx, blockStart, sub_len, sub_count);
                    wrapIdx += (int)(sub_len * 2);
                }
                if (todo_count <= step_subcount) break;
                todo_count -= step_subcount;
                blockStart += (int)(step_subcount << (int)d.acm_level);
            }
        }

        private static int DecodeBlock(Dec d)
        {
            d.block_ready = false;
            d.block_pos = 0;
            int pwr, val;
            try
            {
                pwr = GetBitsExpectEof(d, 4);
                val = GetBitsExpectEof(d, 16);
            }
            catch (AcmEx e) { return e.Code; }
            int count = 1 << pwr;
            int x = 0;
            for (int i = 0; i < count; i++) { d.ampbuf[0x8000 + i] = x; x += val; }
            x = -val;
            for (int i = 1; i <= count; i++) { d.ampbuf[0x8000 - i] = x; x -= val; }

            int err;
            try { err = FillBlock(d); }
            catch (AcmEx e) { return e.Code; }
            if (err <= 0) return err;
            JuggleBlock(d);
            d.block_ready = true;
            return 1;
        }

        private static int Read(Dec d, byte[] dst, int dstOffset, int numBytes)
        {
            int numwords = numBytes / 2;
            if (d.stream_pos >= d.total_values) return 0;
            if (!d.block_ready)
            {
                int err = DecodeBlock(d);
                if (err == ACM_EXPECTED_EOF) return 0;
                if (err < 0) return err;
            }
            int avail = (int)(d.block_len - d.block_pos);
            if (avail < numwords) numwords = avail;
            if (d.stream_pos + (uint)numwords > d.total_values)
                numwords = (int)(d.total_values - d.stream_pos);
            if (d.info_channels > 1)
                numwords -= numwords % (int)d.info_channels;
            int gotbytes;
            if (dst != null)
            {
                int srcIdx = (int)d.block_pos;
                int dstIdx = dstOffset;
                for (int i = 0; i < numwords; i++)
                {
                    int val = d.block[srcIdx + i] >> (int)d.acm_level;
                    dst[dstIdx++] = (byte)(val & 0xFF);
                    dst[dstIdx++] = (byte)((val >> 8) & 0xFF);
                }
                gotbytes = numwords * 2;
            }
            else
            {
                gotbytes = numwords * 2;
            }
            if (gotbytes >= 0)
            {
                d.stream_pos += (uint)numwords;
                d.block_pos += (uint)numwords;
                if (d.block_pos == d.block_len) d.block_ready = false;
            }
            return gotbytes;
        }

    }
}
