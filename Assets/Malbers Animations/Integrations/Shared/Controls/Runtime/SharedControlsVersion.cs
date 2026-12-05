namespace MalbersAnimations.Controls
{
    /// <summary>
    /// The version of the shared controls module (<c>Malbers Animations/Shared/Controls</c>). Every product that ships
    /// this folder ships the same files with the same GUIDs; the last package imported wins. Products compare
    /// <see cref="Current"/> with the version they were built against and warn (never fail) when it's older.
    /// </summary>
    public static class SharedControlsVersion
    {
        /// <summary>
        /// Raise by one whenever anything is added to the shared controls module.
        /// 1: first release (Inventory V3). 2: QuestForge adopts it (<c>InputActionBindingProvider.AdoptOverrides</c>).
        /// 3: <c>MalbersCameraInput</c> (the camera pauses behind screens).
        /// </summary>
        public const int Current = 3;

        /// <summary>True when the installed module is at least <paramref name="required"/>.</summary>
        public static bool AtLeast(int required) => Current >= required;
    }
}
