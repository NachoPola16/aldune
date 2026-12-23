package app.aldune.data

import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

/** v1 → v2 (F5): la tabla de conflictos de la sync. No toca ninguna fila existente. */
val MIGRATION_1_2 = object : Migration(1, 2) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL(
            "CREATE TABLE IF NOT EXISTS `sync_conflict` (`noteId` TEXT NOT NULL, `detectedAt` TEXT NOT NULL, " +
                "`payloadCipher` BLOB NOT NULL, `nonce` BLOB NOT NULL, `tag` BLOB NOT NULL, PRIMARY KEY(`noteId`))",
        )
    }
}

/**
 * v2 → v3 (varios perfiles): `sync_base` y `sync_conflict` pasan a clave (profileId, noteId). Las filas que había son del único perfil de
 * entonces, que sigue existiendo con el id fijo `default` (ver `LEGACY_PROFILE_ID` en syncclient). SQLite no cambia una clave primaria: se
 * recrea la tabla y se copian las filas.
 */
val MIGRATION_2_3 = object : Migration(2, 3) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("CREATE TABLE `sync_base_new` (`profileId` TEXT NOT NULL, `noteId` TEXT NOT NULL, `updatedAt` TEXT NOT NULL, `deviceId` TEXT NOT NULL, PRIMARY KEY(`profileId`, `noteId`))")
        db.execSQL("INSERT INTO `sync_base_new` (`profileId`, `noteId`, `updatedAt`, `deviceId`) SELECT 'default', `noteId`, `updatedAt`, `deviceId` FROM `sync_base`")
        db.execSQL("DROP TABLE `sync_base`")
        db.execSQL("ALTER TABLE `sync_base_new` RENAME TO `sync_base`")

        db.execSQL(
            "CREATE TABLE `sync_conflict_new` (`profileId` TEXT NOT NULL, `noteId` TEXT NOT NULL, `detectedAt` TEXT NOT NULL, " +
                "`payloadCipher` BLOB NOT NULL, `nonce` BLOB NOT NULL, `tag` BLOB NOT NULL, PRIMARY KEY(`profileId`, `noteId`))",
        )
        db.execSQL(
            "INSERT INTO `sync_conflict_new` (`profileId`, `noteId`, `detectedAt`, `payloadCipher`, `nonce`, `tag`) " +
                "SELECT 'default', `noteId`, `detectedAt`, `payloadCipher`, `nonce`, `tag` FROM `sync_conflict`",
        )
        db.execSQL("DROP TABLE `sync_conflict`")
        db.execSQL("ALTER TABLE `sync_conflict_new` RENAME TO `sync_conflict`")
    }
}

/** v8 → v9: the history of protected notes (envelopes encrypted with the note password; local, never synced). */
val MIGRATION_8_9 = object : Migration(8, 9) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL(
            "CREATE TABLE IF NOT EXISTS `protected_note_version` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `noteId` TEXT NOT NULL, " +
                "`savedAt` TEXT NOT NULL, `salt` TEXT NOT NULL, `content` TEXT NOT NULL)",
        )
        db.execSQL("CREATE INDEX IF NOT EXISTS `index_protected_note_version_noteId_id` ON `protected_note_version` (`noteId`, `id`)")
    }
}

/** v7 → v8: plazo propio de la nota para «borrar tareas hechas» (minutos; 0 = sin regla propia). Las notas que había quedan como estaban. */
val MIGRATION_7_8 = object : Migration(7, 8) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("ALTER TABLE `note` ADD COLUMN `completedTasksDelay` INTEGER NOT NULL DEFAULT 0")
    }
}

/**
 * v6 → v7: el contenido de la última versión acordada de cada nota, en tres columnas nuevas (nulas) de `sync_base`. Las filas que había
 * quedan sin copia: dos ediciones concurrentes de esas notas siguen siendo un conflicto hasta la siguiente pasada, que la guarda.
 */
val MIGRATION_6_7 = object : Migration(6, 7) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("ALTER TABLE `sync_base` ADD COLUMN `baseCipher` BLOB")
        db.execSQL("ALTER TABLE `sync_base` ADD COLUMN `baseNonce` BLOB")
        db.execSQL("ALTER TABLE `sync_base` ADD COLUMN `baseTag` BLOB")
    }
}

/** v5 → v6: ajuste de tareas hechas por nota (0 = según los ajustes del dispositivo) y la tabla del historial de versiones. Las notas que había quedan como estaban. */
val MIGRATION_5_6 = object : Migration(5, 6) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("ALTER TABLE `note` ADD COLUMN `completedTasks` INTEGER NOT NULL DEFAULT 0")
        // Historial de versiones local (no se sincroniza).
        db.execSQL(
            "CREATE TABLE IF NOT EXISTS `note_version` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, `noteId` TEXT NOT NULL, `savedAt` TEXT NOT NULL, " +
                "`textCipher` BLOB NOT NULL, `nonce` BLOB NOT NULL, `tag` BLOB NOT NULL)",
        )
        db.execSQL("CREATE INDEX IF NOT EXISTS `index_note_version_noteId_id` ON `note_version` (`noteId`, `id`)")
    }
}

/** v4 → v5: fijada arriba (0 = no). Las notas que había quedan sin fijar. */
val MIGRATION_4_5 = object : Migration(4, 5) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("ALTER TABLE `note` ADD COLUMN `pinnedToTop` INTEGER NOT NULL DEFAULT 0")
    }
}

/** v3 → v4: el nombre visible de las notas protegidas (en claro, opcional). Las filas que había quedan con `NULL`: «Nota protegida», como antes. */
val MIGRATION_3_4 = object : Migration(3, 4) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("ALTER TABLE `note` ADD COLUMN `protectedTitle` TEXT")
    }
}
