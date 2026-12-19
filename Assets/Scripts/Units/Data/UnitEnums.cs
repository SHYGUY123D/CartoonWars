namespace InklineSiege.Units
{
    /// What kind of hit it is. The Hit Reaction Table decides how victims react to each kind.
    public enum HitType { Slash, Blunt, Pierce, Projectile, Shove, Spear }   // Spear = the castle tower's shots

    /// The unit's job. Tanks take less knockback (Battle Settings > Tank knockback).
    public enum UnitRole { Melee, Ranged, Reach, Tank, Fast }

    /// Light or heavy hit. Heavy hits stagger more, push farther and can cancel a wind-up.
    public enum HitForce { Light, Heavy }

    /// Which attack animation the unit plays (wind-up -> strike -> recovery).
    public enum AttackStyle { OverheadSwing, HorizontalSlash, SlingshotPull, Thrust, DoorShove, DoubleJab }

    /// Which weapon is drawn in the unit's hand.
    public enum WeaponKind { Club, RustySword, Slingshot, Pitchfork, Door, Stick }
}
