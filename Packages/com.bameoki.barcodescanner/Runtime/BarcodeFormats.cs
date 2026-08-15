using System;
using System.Collections.Generic;
using ZXing;

namespace Bameoki.BarcodeScanner
{
    /// <summary>
    /// 인스펙터에서 체크박스로 고르는 바코드 포맷 마스크.
    ///
    /// ZXing의 <see cref="BarcodeFormat"/>을 그대로 노출하지 않는 이유는 두 가지다.
    /// 거기엔 All_1D 같은 조합값이 섞여 있어 마스크 UI가 어그러지고, 이 스캐너가 쓰지 않는
    /// 포맷까지 전부 나열된다.
    /// </summary>
    [Flags]
    public enum BarcodeFormats
    {
        None = 0,

        // 1D
        Ean13 = 1 << 0,
        Ean8 = 1 << 1,
        UpcA = 1 << 2,
        UpcE = 1 << 3,
        Code128 = 1 << 4,
        Code39 = 1 << 5,
        Code93 = 1 << 6,
        Itf = 1 << 7,
        Codabar = 1 << 8,

        // 2D — 스캔 영역이 가로로 납작하면 잘 안 잡히니 scanRegion도 같이 넓혀야 한다.
        QrCode = 1 << 9,
        DataMatrix = 1 << 10,
        Aztec = 1 << 11,
        Pdf417 = 1 << 12
    }

    public static class BarcodeFormatsExtensions
    {
        private static readonly (BarcodeFormats Flag, BarcodeFormat Format)[] Map =
        {
            (BarcodeFormats.Ean13, BarcodeFormat.EAN_13),
            (BarcodeFormats.Ean8, BarcodeFormat.EAN_8),
            (BarcodeFormats.UpcA, BarcodeFormat.UPC_A),
            (BarcodeFormats.UpcE, BarcodeFormat.UPC_E),
            (BarcodeFormats.Code128, BarcodeFormat.CODE_128),
            (BarcodeFormats.Code39, BarcodeFormat.CODE_39),
            (BarcodeFormats.Code93, BarcodeFormat.CODE_93),
            (BarcodeFormats.Itf, BarcodeFormat.ITF),
            (BarcodeFormats.Codabar, BarcodeFormat.CODABAR),
            (BarcodeFormats.QrCode, BarcodeFormat.QR_CODE),
            (BarcodeFormats.DataMatrix, BarcodeFormat.DATA_MATRIX),
            (BarcodeFormats.Aztec, BarcodeFormat.AZTEC),
            (BarcodeFormats.Pdf417, BarcodeFormat.PDF_417)
        };

        /// <summary>ZXing의 <c>PossibleFormats</c>에 넣을 목록으로 바꾼다.</summary>
        public static List<BarcodeFormat> ToZXingFormats(this BarcodeFormats formats)
        {
            List<BarcodeFormat> result = new List<BarcodeFormat>();

            foreach ((BarcodeFormats flag, BarcodeFormat format) in Map)
            {
                if ((formats & flag) != 0)
                {
                    result.Add(format);
                }
            }

            return result;
        }

        /// <summary>마스크에 해당 포맷이 포함되어 있는지. 매핑에 없는 포맷은 항상 false.</summary>
        public static bool Contains(this BarcodeFormats formats, BarcodeFormat format)
        {
            foreach ((BarcodeFormats flag, BarcodeFormat mapped) in Map)
            {
                if (mapped == format)
                {
                    return (formats & flag) != 0;
                }
            }

            return false;
        }
    }
}
