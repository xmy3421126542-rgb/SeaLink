package local.sealink;

/** Limits shared by the game adapter and the standalone regression tests. */
final class Protocol {
    static final int VERSION = 1;
    static final int MAX_BYTES = 2048;
    static final int MAX_RESULTS = 96;

    private Protocol() {}

    static void check(boolean ok, String message) {
        if (!ok) throw new IllegalArgumentException(message);
    }

    static void checkRequest(String op, int count, boolean paused, boolean control) {
        boolean write = switch (op) {
            case "ping", "read", "find", "hotbar", "stop" -> false;
            case "look", "slot", "move", "place", "build" -> true;
            default -> throw new IllegalArgumentException("unsupported");
        };
        check(!paused || op.equals("ping") || op.equals("stop"), "paused");
        check(!write || control, "read-only");
        boolean valid = switch (op) {
            case "ping", "hotbar", "stop" -> count == 0;
            case "slot" -> count == 1;
            case "look", "move" -> count == 2;
            case "find" -> count == 2 || count == 3;
            case "read", "place" -> count == 3;
            case "build" -> count == 4;
            default -> false;
        };
        check(valid, "wrong argument count");
    }

    static float angle(String value, int limit) {
        float angle = Float.parseFloat(value);
        check(Float.isFinite(angle) && Math.abs(angle) <= limit, "invalid angle");
        return angle;
    }

    static int radius(int value) {
        check(value >= 1 && value <= 20, "radius 1..20");
        return value;
    }

    static int maxResults(int value) {
        check(value >= 1 && value <= MAX_RESULTS, "maxResults 1..96");
        return value;
    }

    static void checkMove(String direction, int count) {
        check(direction.matches("forward|back|left|right|jump") && count >= 1 && count <= 20, "movement");
    }

    static void checkBuildId(String id) {
        check(id.matches("minecraft:[a-z_]+"), "vanilla block ID");
    }
}
