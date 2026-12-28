package local.sealink;

import net.minecraft.client.Minecraft;
import net.minecraft.core.Registry;
import net.minecraft.world.item.Item;
import net.minecraft.world.level.block.Block;
import net.minecraft.world.level.block.state.BlockState;

final class GameVersion {
    static final Registry<Block> BLOCK = Registry.BLOCK;
    static final Registry<Item> ITEM = Registry.ITEM;

    static boolean replaceable(BlockState state) {
        return state.getMaterial().isReplaceable();
    }

    static void command(Minecraft minecraft, String command) {
        minecraft.player.commandSigned(command, null);
    }
}
