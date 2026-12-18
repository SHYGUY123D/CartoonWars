namespace InklineSiege.Units
{
    /// Everything a victim needs to know about a hit, so it can react properly.
    public struct HitInfo
    {
        public Unit attacker;     // null for the tower
        public float damage;
        public HitType type;
        public HitForce force;
        public int direction;     // +1 = pushes toward the right, -1 = toward the left
    }
}
