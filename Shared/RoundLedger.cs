namespace Aero.Recoil.Shared
{
    /// Counts the rounds a controller fires between two late updates, so the late update can give each round after the
    /// first its own recoil kick. Only one controller (the local player's) is tracked at a time; another controller
    /// can neither take nor clear the count. No game types, so it can be tested on its own.
    public sealed class RoundLedger
    {
        object _owner;
        int _count;

        public void OnRound(object controller)
        {
            if (!ReferenceEquals(_owner, controller)) { _owner = controller; _count = 0; }
            _count++;
        }

        /// Returns how many rounds beyond the first the controller fired since the last take, and resets the count.
        public int TakeReplays(object controller)
        {
            if (!ReferenceEquals(_owner, controller)) return 0;
            int n = _count;
            _count = 0;
            return n > 1 ? n - 1 : 0;
        }
    }
}
