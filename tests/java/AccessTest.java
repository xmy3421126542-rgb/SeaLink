package local.sealink;

import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.Map;
import java.util.UUID;

/** Run as a plain Java main class. Uses only synthetic identities in a temporary directory. */
public final class AccessTest {
    private static int checks;

    private static void ok(boolean condition, String label) {
        if (!condition) throw new AssertionError(label);
        checks++;
    }

    @FunctionalInterface
    private interface Action {
        void run() throws IOException;
    }

    private static void reject(Class<? extends Exception> type, Action action, String label) {
        try {
            action.run();
        } catch (Exception e) {
            if (!type.isInstance(e)) throw new AssertionError(label, e);
            checks++;
            return;
        }
        throw new AssertionError("Unexpected success: " + label);
    }

    private static void binding(Path directory) throws IOException {
        var name = directory.resolve("owner.txt");
        var uuid = directory.resolve("owner.uuid");
        var id = UUID.randomUUID();
        var access = new LocalAccess(directory);
        access.load();
        ok(!access.bound() && !access.enabled(), "new install");
        ok(!access.toggle("Player", id, false), "unbound control");
        ok(!Files.exists(name) && !Files.exists(uuid), "no identity saved before binding");
        reject(IOException.class, () -> access.bind("Player", null), "missing UUID");
        reject(IOException.class, () -> access.bind(null, id), "missing name");
        for (String invalid : new String[]{"", " \u3000 ", "A\r", "x\ny", "a\tb", "x\u007fy",
                "\u202eabc", "ab\u200bcd", "a\u2028b", "a\u2029b", "x\ud800", "🦉".repeat(65)}) {
            reject(IOException.class, () -> access.bind(invalid, id), "invalid name");
        }
        ok(!Files.exists(name) && !Files.exists(uuid), "invalid bind leaves no files");
        String player = "雪 原 🦉 Z";
        access.bind("\u3000" + player + " ", id);
        ok(access.bound() && !access.enabled(), "initial read-only");
        ok(access.matches("雪 原 🦉 z", id) && access.matches(player + " ", id), "Unicode, spaces, case");
        ok(!access.matches("Other", id) && !access.matches(player, UUID.randomUUID()), "dual identity");
        ok(!access.matches(player, null) && !access.matches(null, id), "no null identities");
        reject(IOException.class, () -> access.bind("Other", id), "no overwrite");
        ok(Files.readString(name).equals(player), "original identity intact");
        ok(!access.toggle(player, id, true), "paused control");
        ok(!access.toggle(player, UUID.randomUUID(), false), "wrong UUID");
        ok(!access.toggle("Other", id, false), "wrong name");
        String old = access.session();
        ok(access.toggle(player, id, false), "opt-in");
        long now = System.currentTimeMillis();
        ok(!access.accepts(old, now, now), "pre-authorization request invalidated");
        ok(access.accepts(access.session(), now - 2999, now), "recent request");
        ok(!access.accepts(access.session(), now - 3000, now), "expired request");
        ok(!access.accepts(access.session(), now + 3000, now), "future request");
        ok(!access.accepts(access.session(), Long.MIN_VALUE, now), "timestamp overflow");
        old = access.session();
        ok(!access.toggle(player, id, false), "toggle off");
        ok(!access.enabled() && !access.accepts(old, now, now), "toggle invalidation");
        ok(access.toggle(player, id, false), "second opt-in");
        old = access.session();
        access.reset();
        ok(!access.enabled() && !access.accepts(old, now, now), "world or pause reset");
        ok(access.toggle(player, id, false), "new session");
        access.load();
        ok(!access.enabled() && access.matches(player, id), "reload remains read-only");
        Files.writeString(name, "Legacy_01");
        Files.writeString(uuid, id.toString());
        access.load();
        ok(access.matches("LEGACY_01", id) && !access.enabled(), "version 1.1 migration");
        Files.writeString(name, "\ufeff " + "🦉".repeat(64) + " \r\n");
        Files.writeString(uuid, "\ufeff" + id.toString().toUpperCase(java.util.Locale.ROOT) + "\n");
        access.load();
        ok(access.matches("🦉".repeat(64), id), "UTF-8 BOM and 64 code points");
        ok(access.toggle("🦉".repeat(64), id, false), "64 code point opt-in");
        Files.delete(uuid);
        reject(IOException.class, access::load, "missing UUID file");
        ok(!access.bound() && !access.enabled(), "failed reload revokes control");
        reject(IOException.class, () -> access.bind("Other", id), "partial file prevents rebind");
        ok(!Files.exists(uuid), "rollback partial bind");
        Files.writeString(uuid, "1-2-3-4-5");
        reject(IOException.class, access::load, "short UUID");
        Files.writeString(uuid, id.toString());
        for (String invalid : new String[]{"A\nB", "A\n\n", "A\u0000", "B\ufeff", "\tB", "🐧".repeat(129)}) {
            Files.writeString(name, invalid);
            reject(IOException.class, access::load, "invalid name file");
        }
        Files.delete(name);
        reject(IOException.class, access::load, "missing name file");
        ok(!access.bound() && !access.enabled(), "UUID alone cannot authorize");
    }

    private static void protocol() {
        ok(Protocol.VERSION == 1 && Protocol.MAX_BYTES == 2048 && Protocol.MAX_RESULTS == 96,
                "wire compatibility");
        var read = Map.of("stop", 0, "ping", 0, "read", 3, "hotbar", 0, "find", 2);
        var write = Map.of("look", 2, "slot", 1, "move", 2, "place", 3, "build", 4);
        read.forEach((op, count) -> {
            Protocol.checkRequest(op, count, false, false);
            if (op.equals("stop") || op.equals("ping")) Protocol.checkRequest(op, count, true, false);
            else reject(IllegalArgumentException.class, () -> Protocol.checkRequest(op, count, true, false),
                    "paused " + op);
            reject(IllegalArgumentException.class, () -> Protocol.checkRequest(op, count + 2, false, false),
                    "extra arguments " + op);
        });
        write.forEach((op, count) -> {
            Protocol.checkRequest(op, count, false, true);
            reject(IllegalArgumentException.class, () -> Protocol.checkRequest(op, count, false, false),
                    "read-only " + op);
            reject(IllegalArgumentException.class, () -> Protocol.checkRequest(op, count, true, true),
                    "paused " + op);
            reject(IllegalArgumentException.class, () -> Protocol.checkRequest(op, count - 1, false, true),
                    "missing arguments " + op);
        });
        Protocol.checkRequest("find", 3, false, false);
        reject(IllegalArgumentException.class, () -> Protocol.checkRequest("command", 1, false, true),
                "unknown command");
        ok(Protocol.radius(1) == 1 && Protocol.radius(20) == 20, "radius limits");
        ok(Protocol.maxResults(1) == 1 && Protocol.maxResults(96) == 96, "result limits");
        reject(IllegalArgumentException.class, () -> Protocol.radius(0), "zero radius");
        reject(IllegalArgumentException.class, () -> Protocol.radius(21), "excess radius");
        reject(IllegalArgumentException.class, () -> Protocol.maxResults(0), "zero result limit");
        reject(IllegalArgumentException.class, () -> Protocol.maxResults(97), "excess result limit");
        ok(Protocol.angle("360", 360) == 360 && Protocol.angle("-90", 90) == -90, "angle limits");
        for (String angle : new String[]{"NaN", "Infinity", "-91", "90.5"})
            reject(IllegalArgumentException.class, () -> Protocol.angle(angle, 90), "invalid angle");
        Protocol.checkMove("jump", 1);
        Protocol.checkMove("forward", 20);
        reject(IllegalArgumentException.class, () -> Protocol.checkMove("back", 0), "zero movement");
        reject(IllegalArgumentException.class, () -> Protocol.checkMove("left", 21), "long movement");
        reject(IllegalArgumentException.class, () -> Protocol.checkMove("fly", 1), "invalid movement");
        Protocol.checkBuildId("minecraft:oak_planks");
        for (String id : new String[]{"stone", "other:stone", "minecraft:stone replace", "minecraft:stone\n"})
            reject(IllegalArgumentException.class, () -> Protocol.checkBuildId(id), "invalid block ID");
    }

    public static void main(String[] args) throws IOException {
        Path directory = Files.createTempDirectory("sealink-test-");
        try {
            binding(directory);
            protocol();
        } finally {
            Files.deleteIfExists(directory.resolve("owner.txt"));
            Files.deleteIfExists(directory.resolve("owner.uuid"));
            Files.delete(directory);
        }
        System.out.println("PASS " + checks + " binding, session and protocol checks");
    }
}
