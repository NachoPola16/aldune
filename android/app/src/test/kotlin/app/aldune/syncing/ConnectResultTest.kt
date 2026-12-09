package app.aldune.syncing

import app.aldune.syncclient.SyncFailure
import app.aldune.syncclient.SyncFailureKind
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ConnectResultTest {
    @Test fun `a redeemed invitation is given back after every outcome that leaves nothing connected`() {
        assertTrue(ConnectResult.Failed(SyncFailure(SyncFailureKind.KEY_CHANGED)).leavesNothingConnected())
        assertTrue(ConnectResult.Failed(SyncFailure(SyncFailureKind.OFFLINE)).leavesNothingConnected())
        assertTrue(ConnectResult.AlreadyConnected("Familia").leavesNothingConnected())
        assertTrue(ConnectResult.SpaceOnOtherServer.leavesNothingConnected())
    }

    @Test fun `it is kept when connected, and while the user is still deciding`() {
        assertFalse(ConnectResult.Connected.leavesNothingConnected())
        assertFalse(ConnectResult.NeedsChoice(3, "space-u-abcd1234", canDiscard = false).leavesNothingConnected())
    }
}
