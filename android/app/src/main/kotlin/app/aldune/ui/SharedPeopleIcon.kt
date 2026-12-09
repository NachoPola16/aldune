package app.aldune.ui

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.unit.dp

/**
 * Two heads: «this note is shared with other people». The badge on a shared note used the system share glyph (three linked dots), which
 * reads as a button that shares the note; this one only states a fact. Material's "people" outline, drawn here because the extended
 * icon set is not a dependency.
 */
internal val SharedPeopleIcon: ImageVector by lazy {
    ImageVector.Builder("SharedPeople", 24.dp, 24.dp, 24f, 24f).addPath(
        PathParser().parsePathString(
            "M16,11c1.66,0 2.99,-1.34 2.99,-3S17.66,5 16,5c-1.66,0 -3,1.34 -3,3s1.34,3 3,3zM8,11c1.66,0 2.99,-1.34 2.99,-3S9.66,5 8,5C6.34,5 5,6.34 5,8s1.34,3 3,3z" +
                "M8,13c-2.33,0 -7,1.17 -7,3.5V19h14v-2.5c0,-2.33 -4.67,-3.5 -7,-3.5zM16,13c-0.29,0 -0.62,0.02 -0.97,0.05 1.16,0.84 1.97,1.97 1.97,3.45V19h6v-2.5c0,-2.33 -4.67,-3.5 -7,-3.5z",
        ).toNodes(),
        fill = SolidColor(Color.Black),
    ).build()
}
