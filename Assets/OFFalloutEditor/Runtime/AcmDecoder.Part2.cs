using System;

namespace OFFalloutEditor
{
    public static partial class AcmDecoder
    {
        private static void FZero(Dec d, uint col)
        {
            for (uint i = 0; i < d.acm_rows; i++) SetPos(d, i, col, 0);
        }

        private static void FBad()
        {
            throw new AcmEx(ACM_ERR_CORRUPT);
        }

        private static void FLinear(Dec d, int ind, uint col)
        {
            int middle = 1 << (ind - 1);
            for (uint i = 0; i < d.acm_rows; i++)
            {
                int b = GetBits(d, ind);
                SetPos(d, i, col, b - middle);
            }
        }

        private static void FK13(Dec d, uint col)
        {
            for (uint i = 0; i < d.acm_rows; )
            {
                uint b;
                b = (uint)GetBits(d, 1);
                if (b == 0)
                {
                    SetPos(d, i++, col, 0);
                    if (i >= d.acm_rows) break;
                    SetPos(d, i, col, 0);
                    i++;
                    continue;
                }
                b = (uint)GetBits(d, 1);
                if (b == 0)
                {
                    SetPos(d, i, col, 0);
                    i++;
                    continue;
                }
                b = (uint)GetBits(d, 1);
                SetPos(d, i, col, (b == 0) ? -1 : 1);
                i++;
            }
        }

        // The remaining fillers follow the C source exactly.
        // (omitted here for brevity? No, must include all.)

        private static void FK12(Dec d, uint col)
        {
            for (uint i = 0; i < d.acm_rows; i++)
            {
                uint b = (uint)GetBits(d, 1);
                if (b == 0) { SetPos(d, i, col, 0); continue; }
                b = (uint)GetBits(d, 1);
                SetPos(d, i, col, (b == 0) ? -1 : 1);
            }
        }

        private static void FK24(Dec d, uint col)
        {
            int[] map = new[] { -2, -1, 1, 2 };
            for (uint i = 0; i < d.acm_rows; )
            {
                uint b = (uint)GetBits(d, 1);
                if (b == 0)
                {
                    SetPos(d, i++, col, 0);
                    if (i >= d.acm_rows) break;
                    SetPos(d, i, col, 0);
                    i++;
                    continue;
                }
                b = (uint)GetBits(d, 1);
                if (b == 0) { SetPos(d, i, col, 0); i++; continue; }
                b = (uint)GetBits(d, 2);
                SetPos(d, i, col, map[b]);
                i++;
            }
        }

        private static void FK23(Dec d, uint col)
        {
            int[] map = new[] { -2, -1, 1, 2 };
            for (uint i = 0; i < d.acm_rows; i++)
            {
                uint b = (uint)GetBits(d, 1);
                if (b == 0) { SetPos(d, i, col, 0); continue; }
                b = (uint)GetBits(d, 2);
                SetPos(d, i, col, map[b]);
            }
        }

        private static void FK35(Dec d, uint col)
        {
            int[] mapNear = new[] { -3, -2, 2, 3 };
            for (uint i = 0; i < d.acm_rows; )
            {
                uint b = (uint)GetBits(d, 1);
                if (b == 0)
                {
                    SetPos(d, i++, col, 0);
                    if (i >= d.acm_rows) break;
                    SetPos(d, i, col, 0);
                    i++;
                    continue;
                }
                b = (uint)GetBits(d, 1);
                if (b == 0) { SetPos(d, i, col, 0); i++; continue; }
                b = (uint)GetBits(d, 1);
                if (b == 0)
                {
                    b = (uint)GetBits(d, 1);
                    SetPos(d, i, col, (b == 0) ? -1 : 1);
                    i++;
                    continue;
                }
                b = (uint)GetBits(d, 2);
                SetPos(d, i, col, mapNear[b]);
                i++;
            }
        }

        private static void FK34(Dec d, uint col)
        {
            int[] mapNear = new[] { -3, -2, 2, 3 };
            for (uint i = 0; i < d.acm_rows; i++)
            {
                uint b = (uint)GetBits(d, 1);
                if (b == 0) { SetPos(d, i, col, 0); continue; }
                b = (uint)GetBits(d, 1);
                if (b == 0)
                {
                    b = (uint)GetBits(d, 1);
                    SetPos(d, i, col, (b == 0) ? -1 : 1);
                    continue;
                }
                b = (uint)GetBits(d, 2);
                SetPos(d, i, col, mapNear[b]);
            }
        }

        private static void FK45(Dec d, uint col)
        {
            int[] map3 = new[] { -4, -3, -2, -1, 1, 2, 3, 4 };
            for (uint i = 0; i < d.acm_rows; )
            {
                uint b = (uint)GetBits(d, 1);
                if (b == 0)
                {
                    SetPos(d, i, col, 0); i++;
                    if (i >= d.acm_rows) break;
                    SetPos(d, i, col, 0);
                    i++;
                    continue;
                }
                b = (uint)GetBits(d, 1);
                if (b == 0) { SetPos(d, i, col, 0); i++; continue; }
                b = (uint)GetBits(d, 3);
                SetPos(d, i, col, map3[b]);
                i++;
            }
        }

        private static void FK44(Dec d, uint col)
        {
            int[] map3 = new[] { -4, -3, -2, -1, 1, 2, 3, 4 };
            for (uint i = 0; i < d.acm_rows; i++)
            {
                uint b = (uint)GetBits(d, 1);
                if (b == 0) { SetPos(d, i, col, 0); continue; }
                b = (uint)GetBits(d, 3);
                SetPos(d, i, col, map3[b]);
            }
        }

        private static void FT15(Dec d, uint col)
        {
            for (uint i = 0; i < d.acm_rows; )
            {
                uint b = (uint)GetBits(d, 5);
                if (b >= 3 * 3 * 3) throw new AcmEx(ACM_ERR_CORRUPT);
                int n1 = (int)(b % 3) - 1;
                uint tmp = b / 3;
                int n2 = (int)(tmp % 3) - 1;
                int n3 = (int)(tmp / 3) - 1;
                SetPos(d, i++, col, n1);
                if (i >= d.acm_rows) break;
                SetPos(d, i++, col, n2);
                if (i >= d.acm_rows) break;
                SetPos(d, i, col, n3);
                i++;
            }
        }

        private static void FT27(Dec d, uint col)
        {
            for (uint i = 0; i < d.acm_rows; )
            {
                uint b = (uint)GetBits(d, 7);
                if (b >= 5 * 5 * 5) throw new AcmEx(ACM_ERR_CORRUPT);
                int n1 = (int)(b % 5) - 2;
                uint tmp = b / 5;
                int n2 = (int)(tmp % 5) - 2;
                int n3 = (int)(tmp / 5) - 2;
                SetPos(d, i++, col, n1);
                if (i >= d.acm_rows) break;
                SetPos(d, i++, col, n2);
                if (i >= d.acm_rows) break;
                SetPos(d, i, col, n3);
                i++;
            }
        }

        private static void FT37(Dec d, uint col)
        {
            for (uint i = 0; i < d.acm_rows; )
            {
                uint b = (uint)GetBits(d, 7);
                if (b >= 11 * 11) throw new AcmEx(ACM_ERR_CORRUPT);
                int n1 = (int)(b % 11) - 5;
                int n2 = (int)(b / 11) - 5;
                SetPos(d, i++, col, n1);
                if (i >= d.acm_rows) break;
                SetPos(d, i, col, n2);
                i++;
            }
        }

        private static void Filler(Dec d, int ind, uint col)
        {
            switch (ind)
            {
                case 0: FZero(d, col); break;
                case 1: case 2: FBad(); break;
                case 3: case 4: case 5: case 6: case 7:
                case 8: case 9: case 10: case 11: case 12:
                case 13: case 14: case 15: case 16:
                    FLinear(d, ind, col); break;
                case 17: FK13(d, col); break;
                case 18: FK12(d, col); break;
                case 19: FT15(d, col); break;
                case 20: FK24(d, col); break;
                case 21: FK23(d, col); break;
                case 22: FT27(d, col); break;
                case 23: FK35(d, col); break;
                case 24: FK34(d, col); break;
                case 25: FBad(); break;
                case 26: FK45(d, col); break;
                case 27: FK44(d, col); break;
                case 28: FBad(); break;
                case 29: FT37(d, col); break;
                case 30: case 31: FBad(); break;
            }
        }
    }
}
