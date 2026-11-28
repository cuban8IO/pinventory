using MudBlazor;

namespace Pinventory.Components.Layout;

/// <summary>
/// Farbschema: kühle Schiefer-Grautöne mit Indigo als Hauptfarbe und Bernstein als Akzent.
/// Hell: weiße Flächen auf zartem Grau. Dunkel: tiefes Blaugrau statt reinem Schwarz.
/// </summary>
public static class PinventoryTheme
{
    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#4F46E5",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#F59E0B",
            SecondaryContrastText = "#1F2937",
            Tertiary = "#0D9488",
            Info = "#0284C7",
            Success = "#059669",
            Warning = "#D97706",
            Error = "#DC2626",

            Background = "#F8FAFC",
            BackgroundGray = "#F1F5F9",
            Surface = "#FFFFFF",
            AppbarBackground = "#FFFFFF",
            AppbarText = "#0F172A",
            DrawerBackground = "#FFFFFF",
            DrawerText = "#334155",
            DrawerIcon = "#64748B",

            TextPrimary = "#0F172A",
            TextSecondary = "#64748B",
            ActionDefault = "#64748B",
            LinesDefault = "#E2E8F0",
            LinesInputs = "#CBD5E1",
            Divider = "#E2E8F0",
            TableLines = "#E2E8F0",
            TableHover = "#F1F5F9",
            TableStriped = "#F8FAFC",
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#818CF8",
            PrimaryContrastText = "#0F172A",
            Secondary = "#FBBF24",
            SecondaryContrastText = "#1F2937",
            Tertiary = "#2DD4BF",
            Info = "#38BDF8",
            Success = "#34D399",
            Warning = "#FBBF24",
            Error = "#F87171",

            Background = "#0F172A",
            BackgroundGray = "#172033",
            Surface = "#1E293B",
            AppbarBackground = "#0F172A",
            AppbarText = "#E2E8F0",
            DrawerBackground = "#0F172A",
            DrawerText = "#CBD5E1",
            DrawerIcon = "#94A3B8",

            TextPrimary = "#E2E8F0",
            TextSecondary = "#94A3B8",
            ActionDefault = "#94A3B8",
            LinesDefault = "#334155",
            LinesInputs = "#475569",
            Divider = "#334155",
            TableLines = "#334155",
            TableHover = "#273449",
            TableStriped = "#172033",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography
            {
                FontFamily = ["Segoe UI Variable Text", "Segoe UI", "system-ui", "-apple-system", "Roboto", "Helvetica Neue", "Arial", "sans-serif"],
            },
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "8px",
        },
    };
}
