package app.aldune.data

import androidx.room.testing.MigrationTestHelper
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/**
 * Infraestructura de migraciones desde el primer día: cada versión del esquema exportado en `app/schemas/` se abre y se valida.
 * La 1 → 2 (F5, `sync_conflict`) se prueba con datos de por medio: no debe tocar ninguna fila existente.
 */
@RunWith(AndroidJUnit4::class)
class MigrationTest {
    @get:Rule val helper = MigrationTestHelper(InstrumentationRegistry.getInstrumentation(), AldunaDatabase::class.java)

    @Test fun version1OpensAndValidates() {
        helper.createDatabase("migration-test", 1).use { db ->
            db.execSQL("INSERT INTO tombstone (noteId, deletedAt, deviceId) VALUES ('x', '2026-10-17T10:00:00Z', 'local')")
        }
        helper.runMigrationsAndValidate("migration-test", 1, true).use { }
    }

    @Test fun migration1To2KeepsRowsAndAddsConflictTable() {
        helper.createDatabase("migration-12", 1).use { db ->
            db.execSQL("INSERT INTO tombstone (noteId, deletedAt, deviceId) VALUES ('x', '2026-10-17T10:00:00Z', 'local')")
            db.execSQL("INSERT INTO sync_base (noteId, updatedAt, deviceId) VALUES ('x', '2026-10-17T10:00:00Z', 'pc')")
        }
        helper.runMigrationsAndValidate("migration-12", 2, true, MIGRATION_1_2).use { db ->
            db.query("SELECT deviceId FROM sync_base WHERE noteId = 'x'").use { c ->
                assertTrue(c.moveToFirst())
                assertEquals("pc", c.getString(0))
            }
            db.query("SELECT count(*) FROM tombstone").use { c ->
                c.moveToFirst()
                assertEquals(1, c.getInt(0))
            }
            db.execSQL("INSERT INTO sync_conflict (noteId, detectedAt, payloadCipher, nonce, tag) VALUES ('x', 't', x'00', x'00', x'00')")
        }
    }

    @Test fun migration2To3MovesRowsToTheLegacyProfile() {
        helper.createDatabase("migration-23", 2).use { db ->
            db.execSQL("INSERT INTO sync_base (noteId, updatedAt, deviceId) VALUES ('x', '2026-10-17T10:00:00Z', 'pc')")
            db.execSQL("INSERT INTO sync_conflict (noteId, detectedAt, payloadCipher, nonce, tag) VALUES ('x', 't', x'01', x'02', x'03')")
        }
        helper.runMigrationsAndValidate("migration-23", 3, true, MIGRATION_2_3).use { db ->
            db.query("SELECT profileId, deviceId FROM sync_base WHERE noteId = 'x'").use { c ->
                assertTrue(c.moveToFirst())
                assertEquals("default", c.getString(0))
                assertEquals("pc", c.getString(1))
            }
            db.query("SELECT profileId, detectedAt FROM sync_conflict WHERE noteId = 'x'").use { c ->
                assertTrue(c.moveToFirst())
                assertEquals("default", c.getString(0))
                assertEquals("t", c.getString(1))
            }
            // La misma nota ya puede tener base en otro perfil.
            db.execSQL("INSERT INTO sync_base (profileId, noteId, updatedAt, deviceId) VALUES ('otro', 'x', 't', 'pc')")
        }
    }

    @Test fun migration3To4AddsTheVisibleNameAndKeepsRows() {
        helper.createDatabase("migration-34", 3).use { db ->
            db.execSQL(
                "INSERT INTO note (id, textCipher, nonce, tag, color, createdAt, updatedAt, state, lineEnding, tags, dockPosition, " +
                    "screenOrigin, syncAuthorDeviceId, isProtected, protectedContent) VALUES ('x', x'00', x'00', x'00', '#EBD38B', 't', 't', 0, 0, '[]', " +
                    "NULL, '', NULL, 1, '{}')",
            )
        }
        helper.runMigrationsAndValidate("migration-34", 4, true, MIGRATION_3_4).use { db ->
            db.query("SELECT isProtected, protectedTitle FROM note WHERE id = 'x'").use { c ->
                assertTrue(c.moveToFirst())
                assertEquals(1, c.getInt(0))
                assertTrue(c.isNull(1))
            }
            db.execSQL("UPDATE note SET protectedTitle = 'Banco' WHERE id = 'x'")
        }
    }

    @Test fun migration4To5AddsThePinWithNoNoteFixedAndKeepsRows() {
        helper.createDatabase("migration-45", 4).use { db ->
            db.execSQL(
                "INSERT INTO note (id, textCipher, nonce, tag, color, createdAt, updatedAt, state, lineEnding, tags, dockPosition, " +
                    "screenOrigin, syncAuthorDeviceId, isProtected, protectedContent, protectedTitle) VALUES ('x', x'00', x'00', x'00', '#EBD38B', 't', 't', 0, 0, '[]', " +
                    "NULL, '', NULL, 0, NULL, NULL)",
            )
        }
        helper.runMigrationsAndValidate("migration-45", 5, true, MIGRATION_4_5).use { db ->
            db.query("SELECT pinnedToTop FROM note WHERE id = 'x'").use { c ->
                assertTrue(c.moveToFirst())
                assertEquals(0, c.getInt(0))
            }
            db.execSQL("UPDATE note SET pinnedToTop = 1 WHERE id = 'x'")
        }
    }

    @Test fun migration5To6AddsTheDoneTasksPolicyAndTheVersionHistoryAndKeepsRows() {
        helper.createDatabase("migration-56", 5).use { db ->
            db.execSQL(
                "INSERT INTO note (id, textCipher, nonce, tag, color, createdAt, updatedAt, state, lineEnding, tags, dockPosition, " +
                    "screenOrigin, syncAuthorDeviceId, isProtected, protectedContent, protectedTitle, pinnedToTop) VALUES ('x', x'00', x'00', x'00', " +
                    "'#EBD38B', 't', 't', 0, 0, '[]', NULL, '', NULL, 0, NULL, NULL, 1)",
            )
        }
        helper.runMigrationsAndValidate("migration-56", 6, true, MIGRATION_5_6).use { db ->
            db.query("SELECT pinnedToTop, completedTasks FROM note WHERE id = 'x'").use { c ->
                assertTrue(c.moveToFirst())
                assertEquals(1, c.getInt(0)) // what it had is untouched
                assertEquals(0, c.getInt(1)) // 0 = follow this device's settings
            }
            db.execSQL("INSERT INTO note_version (noteId, savedAt, textCipher, nonce, tag) VALUES ('x', 't', x'00', x'00', x'00')")
        }
    }

    @Test fun migration6To7AddsTheBaseColumnsAndKeepsRows() {
        helper.createDatabase("migration-67", 6).use { db ->
            db.execSQL("INSERT INTO sync_base (profileId, noteId, updatedAt, deviceId) VALUES ('p', 'x', '2026-10-17T10:00:00Z', 'pc')")
        }
        helper.runMigrationsAndValidate("migration-67", 7, true, MIGRATION_6_7).use { db ->
            db.query("SELECT deviceId, baseCipher FROM sync_base WHERE noteId = 'x'").use { c ->
                assertTrue(c.moveToFirst())
                assertEquals("pc", c.getString(0))
                assertTrue(c.isNull(1)) // the rows that were there have no base copy yet
            }
        }
    }

    @Test fun migration7To8AddsTheNoteDeleteDelayWithNoRuleAndKeepsRows() {
        helper.createDatabase("migration-78", 7).use { db ->
            db.execSQL(
                "INSERT INTO note (id, textCipher, nonce, tag, color, createdAt, updatedAt, state, lineEnding, tags, dockPosition, " +
                    "screenOrigin, syncAuthorDeviceId, isProtected, protectedContent, protectedTitle, pinnedToTop, completedTasks) VALUES ('x', x'00', x'00', x'00', " +
                    "'#EBD38B', 't', 't', 0, 0, '[]', NULL, '', NULL, 0, NULL, NULL, 0, 1)",
            )
        }
        helper.runMigrationsAndValidate("migration-78", 8, true, MIGRATION_7_8).use { db ->
            db.query("SELECT completedTasks, completedTasksDelay FROM note WHERE id = 'x'").use { c ->
                assertTrue(c.moveToFirst())
                assertEquals(1, c.getInt(0)) // the policy it had is untouched
                assertEquals(0, c.getInt(1)) // no rule of its own
            }
            db.execSQL("UPDATE note SET completedTasks = 3, completedTasksDelay = 180 WHERE id = 'x'")
        }
    }
}
