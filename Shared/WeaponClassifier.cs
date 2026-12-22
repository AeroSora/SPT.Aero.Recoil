using EFT.InventoryLogic;

namespace Aero.Recoil.Shared
{
    /// Single source of truth for rifle-vs-pistol dispatch. The rifle and pistol engines are fully
    /// independent; every per-class patch gates on this so neither ever touches the other's weapons.
    public static class WeaponClassifier
    {
        public static bool IsPistol(Weapon weapon)
            => weapon != null && weapon.WeapClass == "pistol";
    }
}
