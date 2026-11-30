namespace RajappanRoomStudio
{
    /// <summary>
    /// Built-in architectural door and window size presets tailored to 1990s Kerala rooms.
    /// </summary>
    public enum RoomOpeningPreset
    {
        StandardInteriorDoor = 0,
        MainEntryDoor = 1,
        DoubleDoor = 2,
        BathroomDoor = 3,
        StandardWindow = 4,
        TallWindow = 5,
        KitchenWindow = 6,
        Ventilator = 7,
        NarrowDoor = 8,
        WideDoor = 9,
        GuestRoomDoor = 10,
        SmallWindow = 11,
        LargeWindow = 12,
        KeralaTraditionalWindow = 13,
        HighWindow = 14
    }

    /// <summary>
    /// Provides default dimensions and factory helpers for <see cref="RoomOpeningPreset"/> values.
    /// </summary>
    public static class RoomOpeningPresets
    {
        public static RoomOpening Create(
            RoomOpeningPreset preset,
            RoomWallSide wall = RoomWallSide.North,
            float horizontalOffset = 0f)
        {
            GetValues(preset, out RoomOpeningType type, out float width, out float height, out float verticalOffset);
            return new RoomOpening(type, wall, horizontalOffset, width, height, verticalOffset);
        }

        public static void ApplyPreset(RoomOpening target, RoomOpeningPreset preset)
        {
            if (target == null)
            {
                return;
            }

            GetValues(preset, out RoomOpeningType type, out float width, out float height, out float verticalOffset);
            target.OpeningType = type;
            target.Width = width;
            target.Height = height;
            target.VerticalOffset = verticalOffset;
        }

        public static void GetValues(
            RoomOpeningPreset preset,
            out RoomOpeningType openingType,
            out float width,
            out float height,
            out float verticalOffset)
        {
            switch (preset)
            {
                case RoomOpeningPreset.MainEntryDoor:
                    openingType = RoomOpeningType.Door;
                    width = 1.10f;
                    height = 2.20f;
                    verticalOffset = 0f;
                    break;
                case RoomOpeningPreset.DoubleDoor:
                case RoomOpeningPreset.WideDoor:
                    openingType = RoomOpeningType.Door;
                    width = 1.60f;
                    height = 2.20f;
                    verticalOffset = 0f;
                    break;
                case RoomOpeningPreset.BathroomDoor:
                case RoomOpeningPreset.NarrowDoor:
                    openingType = RoomOpeningType.Door;
                    width = 0.75f;
                    height = 2.00f;
                    verticalOffset = 0f;
                    break;
                case RoomOpeningPreset.GuestRoomDoor:
                    openingType = RoomOpeningType.Door;
                    width = 0.95f;
                    height = 2.10f;
                    verticalOffset = 0f;
                    break;
                case RoomOpeningPreset.SmallWindow:
                    openingType = RoomOpeningType.Window;
                    width = 0.80f;
                    height = 0.90f;
                    verticalOffset = 1.10f;
                    break;
                case RoomOpeningPreset.StandardWindow:
                    openingType = RoomOpeningType.Window;
                    width = 1.20f;
                    height = 1.20f;
                    verticalOffset = 0.90f;
                    break;
                case RoomOpeningPreset.LargeWindow:
                    openingType = RoomOpeningType.Window;
                    width = 1.80f;
                    height = 1.35f;
                    verticalOffset = 0.80f;
                    break;
                case RoomOpeningPreset.KeralaTraditionalWindow:
                    openingType = RoomOpeningType.Window;
                    width = 1.40f;
                    height = 1.40f;
                    verticalOffset = 0.75f;
                    break;
                case RoomOpeningPreset.TallWindow:
                    openingType = RoomOpeningType.Window;
                    width = 1.20f;
                    height = 1.50f;
                    verticalOffset = 0.60f;
                    break;
                case RoomOpeningPreset.KitchenWindow:
                    openingType = RoomOpeningType.Window;
                    width = 1.00f;
                    height = 0.90f;
                    verticalOffset = 1.10f;
                    break;
                case RoomOpeningPreset.HighWindow:
                case RoomOpeningPreset.Ventilator:
                    openingType = RoomOpeningType.Window;
                    width = 0.60f;
                    height = 0.45f;
                    verticalOffset = 2.10f;
                    break;
                case RoomOpeningPreset.StandardInteriorDoor:
                default:
                    openingType = RoomOpeningType.Door;
                    width = 0.90f;
                    height = 2.10f;
                    verticalOffset = 0f;
                    break;
            }
        }
    }
}
