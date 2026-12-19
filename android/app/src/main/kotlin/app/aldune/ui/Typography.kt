package app.aldune.ui

import androidx.compose.material3.Typography
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.unit.sp
import app.aldune.text.AppPalette
import app.aldune.text.AspectSkin

/** Bash, Telecomunicaciones (claro y oscuro) y Fósforo usan fuente monoespaciada, como Cascadia Mono en Windows. XP y los demás, la de siempre. */
internal fun isMonospaceAspect(appearance: Int): Boolean =
    appearance == AppPalette.TELECOM_LIGHT || appearance == AppPalette.TELECOM_DARK ||
        appearance == AppPalette.BASH || appearance == AppPalette.PHOSPHOR

/**
 * Material's scale snapped to the one Windows uses (11 / 12 / 13 / 14 / 15 / 17 / 20), so the same kind of text has the same size on both.
 * Body text stays at 14 sp (Windows «large»): 13 would shrink first for people who already use a small system font.
 */
internal fun alduneScale(m: Typography = Typography()): Typography {
    fun TextStyle.size(size: Int, line: Int) = copy(fontSize = size.sp, lineHeight = line.sp)
    return m.copy(
        headlineLarge = m.headlineLarge.size(20, 28), headlineMedium = m.headlineMedium.size(20, 28), headlineSmall = m.headlineSmall.size(20, 28),
        titleLarge = m.titleLarge.size(17, 24), titleMedium = m.titleMedium.size(15, 22), titleSmall = m.titleSmall.size(14, 20),
        bodyLarge = m.bodyLarge.size(15, 22), bodyMedium = m.bodyMedium.size(14, 20), bodySmall = m.bodySmall.size(12, 16),
        labelLarge = m.labelLarge.size(13, 18), labelMedium = m.labelMedium.size(12, 16), labelSmall = m.labelSmall.size(11, 16),
    )
}

/** La tipografía de Material con la familia monoespaciada del sistema en los aspectos que la piden. */
internal fun typographyFor(appearance: Int): Typography {
    val base = alduneScale()
    if (AspectSkin.serif(appearance)) {
        // Las libretas: serifa en el texto y los títulos; las etiquetas pequeñas de los botones se quedan como siempre (se leen mejor sin remates).
        fun TextStyle.serif() = copy(fontFamily = FontFamily.Serif)
        return base.copy(
            headlineLarge = base.headlineLarge.serif(), headlineMedium = base.headlineMedium.serif(), headlineSmall = base.headlineSmall.serif(),
            titleLarge = base.titleLarge.serif(), titleMedium = base.titleMedium.serif(), titleSmall = base.titleSmall.serif(),
            bodyLarge = base.bodyLarge.serif(), bodyMedium = base.bodyMedium.serif(), bodySmall = base.bodySmall.serif(),
        )
    }
    if (!isMonospaceAspect(appearance)) return base
    fun TextStyle.mono() = copy(fontFamily = FontFamily.Monospace)
    return base.copy(
        displayLarge = base.displayLarge.mono(), displayMedium = base.displayMedium.mono(), displaySmall = base.displaySmall.mono(),
        headlineLarge = base.headlineLarge.mono(), headlineMedium = base.headlineMedium.mono(), headlineSmall = base.headlineSmall.mono(),
        titleLarge = base.titleLarge.mono(), titleMedium = base.titleMedium.mono(), titleSmall = base.titleSmall.mono(),
        bodyLarge = base.bodyLarge.mono(), bodyMedium = base.bodyMedium.mono(), bodySmall = base.bodySmall.mono(),
        labelLarge = base.labelLarge.mono(), labelMedium = base.labelMedium.mono(), labelSmall = base.labelSmall.mono(),
    )
}
