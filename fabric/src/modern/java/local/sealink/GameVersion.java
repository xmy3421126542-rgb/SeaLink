package local.sealink;

import net.minecraft.client.Minecraft;
import net.minecraft.core.Registry;
import net.minecraft.core.registries.BuiltInRegistries;
import net.minecraft.world.item.Item;
import net.minecraft.world.level.block.Block;
import net.minecraft.world.level.block.state.BlockState;

final class GameVersion {
    static final Registry<Block> BLOCK = BuiltInRegistries.BLOCK;
    static final Registry<Item> ITEM = BuiltInRegistries.ITEM;

    static boolean replaceable(BlockState state) {
        return state.canBeReplaced();
    }

    static void command(Minecraft minecraft, String command) {
        minecraft.getConnection().sendCommand(command);
    }
}
