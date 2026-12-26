namespace BombayBlues.Input
{
    // Moments of the hand controls that other parts listen for without depending on the shell: the hand
    // lessons (design.md 8, step 9) watch them to know a gesture worked. Raised by BBPalmMenu.
    public static class BBHandEvents
    {
        // A game is being played with hands: it draws them itself, and their moves are its own. The app hides its hands and
        // its dock meanwhile, and the palm menu wants a palm held still. The game sets it, and takes it back.
        public static bool InGame { get; set; }

        // The palm turned toward the user and the menu button appeared.
        public static event System.Action PalmShown;
        // The menu button was pinched.
        public static event System.Action PalmMenuOpened;
        // A palm hold recentred the view.
        public static event System.Action Recentered;

        public static void RaisePalmShown() => PalmShown?.Invoke();
        public static void RaisePalmMenuOpened() => PalmMenuOpened?.Invoke();
        public static void RaiseRecentered() => Recentered?.Invoke();
    }
}
