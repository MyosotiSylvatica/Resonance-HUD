using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.Counters;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace ResonanceHUD;

using static ResonanceHUD.Plugin;

// Rasterize digits using a local font. No installed font files are redistributed.
// No font file is packaged. Keep the vector fallback on machines without DIN.
public static class LocalDigits
{
    const string Lib = "gdi32.dll",
        Face = "DIN Next LT Pro";

    [DllImport(Lib)]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport(Lib)]
    static extern bool DeleteDC(IntPtr dc);

    [DllImport(Lib)]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport(Lib)]
    static extern bool DeleteObject(IntPtr obj);

    [DllImport(Lib)]
    static extern IntPtr CreateDIBSection(
        IntPtr dc,
        int[] info,
        uint usage,
        out IntPtr data,
        IntPtr section,
        uint offset
    );

    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern IntPtr CreateFontW(
        int height,
        int width,
        int angle,
        int orientation,
        int weight,
        uint italic,
        uint under,
        uint strike,
        uint charset,
        uint output,
        uint clip,
        uint quality,
        uint pitch,
        string face
    );

    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern int GetTextFaceW(IntPtr dc, int size, System.Text.StringBuilder face);

    [DllImport(Lib)]
    static extern int SetTextColor(IntPtr dc, int color);

    [DllImport(Lib)]
    static extern int SetBkMode(IntPtr dc, int mode);

    [DllImport(Lib, CharSet = CharSet.Unicode)]
    static extern bool TextOutW(IntPtr dc, int x, int y, string text, int count);

    [DllImport(Lib)]
    static extern uint SetTextAlign(IntPtr dc, uint align);

    [DllImport(Lib)]
    static extern bool GdiFlush();

    public static byte[] TryBake()
    {
        const int w = 640,
            h = 112;
        IntPtr dc = IntPtr.Zero,
            bitmap = IntPtr.Zero;
        try
        {
            dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero)
            {
                return null;
            }
            bitmap = CreateDIBSection(
                dc,
                new[] { 40, w, h, 0x200001, 0, 0, 0, 0, 0, 0 },
                0,
                out var ptr,
                IntPtr.Zero,
                0
            );
            if (
                bitmap == IntPtr.Zero
                || ptr == IntPtr.Zero
                || SelectObject(dc, bitmap) == IntPtr.Zero
            )
            {
                return null;
            }
            int[] pixels = new int[w * h];
            Marshal.Copy(pixels, 0, ptr, pixels.Length);
            SetBkMode(dc, 1);
            SetTextColor(dc, 0xffffff);
            SetTextAlign(dc, 24);
            for (int row = 0; row < 2; row++)
            {
                var font = CreateFontW(
                    -44,
                    0,
                    0,
                    0,
                    row == 0 ? 700 : 400,
                    0,
                    0,
                    0,
                    1,
                    0,
                    0,
                    4,
                    0,
                    Face
                );
                if (font == IntPtr.Zero)
                {
                    return null;
                }
                var old = SelectObject(dc, font);
                try
                {
                    var face = new System.Text.StringBuilder(64);
                    if (
                        old == IntPtr.Zero
                        || GetTextFaceW(dc, 64, face) == 0
                        || face.ToString() != Face
                    )
                    {
                        return null;
                    }
                    const string symbols = "0123456789./kg-";
                    for (int i = 0; i < symbols.Length; i++)
                    {
                        if (!TextOutW(dc, 40 * i + 4, 37 + 56 * row, symbols[i].ToString(), 1))
                        {
                            return null;
                        }
                    }
                }
                finally
                {
                    SelectObject(dc, old);
                    DeleteObject(font);
                }
            }
            GdiFlush();
            Marshal.Copy(ptr, pixels, 0, pixels.Length);
            var a = new byte[pixels.Length];
            for (int i = 0; i < a.Length; i++)
            {
                a[i] = (byte)(pixels[i] & 255);
            }
            return a;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (dc != IntPtr.Zero)
            {
                DeleteDC(dc);
            }
            if (bitmap != IntPtr.Zero)
            {
                DeleteObject(bitmap);
            }
        }
    }
}
