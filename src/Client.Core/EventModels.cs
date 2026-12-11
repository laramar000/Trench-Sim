using Rules.Core.Events;
using Rules.Core.State;

namespace Client.Core;

// QoL I1: the models a server event names (the actor first), so a click on its combat-log row can point them out on
// the battlefield. Read only from the event; `EventModelsTests` check against every model id the event carries.
public static class EventModels
{
    public static IReadOnlyList<ModelId> Of(GameEvent e)
    {
        IEnumerable<ModelId> ids = e switch
        {
            ModelDeployed d => [d.Model],
            ActivationStarted a => [a.Model],
            ActivationEnded a => [a.Model],
            ModelStoodUp s => [s.Model],
            ModelMoved m => [m.Model],
            DashDeclared d => [d.Model],
            DashRolled d => [d.Model],
            TreatDeclared t => t.Target == t.Model ? [t.Model] : [t.Model, t.Target],
            TreatRolled t => t.Target == t.Model ? [t.Model] : [t.Model, t.Target],
            SelfActionDeclared s => s.Target is { } t && t != s.Model ? [s.Model, t] : [s.Model],
            SelfActionRolled s => [s.Model, .. s.Target is { } t && t != s.Model ? [t] : Array.Empty<ModelId>(), .. s.StoodUp],
            SideClimbDeclared c => [c.Model],
            SideClimbRolled c => [c.Model],
            MarkersSpent m => [m.Model],
            RangedAttackDeclared r => [r.Attacker, r.Target],
            RangedSuccessRolled r => [r.Attacker, r.Target],
            ShootingTargetRolled s => [s.Attacker, s.Target],
            FriendlyTargetChosen f => [f.Attacker, f.Victim],
            InjuryRolled i => [i.Attacker, i.Target],
            BlastHit b => [b.Attacker, .. b.Hit],
            AttackScattered { Target: { } aimed } s => [s.Attacker, aimed, .. s.Hit],
            AttackScattered s => [s.Attacker, .. s.Hit],
            ScatterMissed { Target: { } aimed } s => [s.Attacker, aimed],
            ScatterMissed s => [s.Attacker],
            PointAttackDeclared p => [p.Attacker],
            PointSuccessRolled p => [p.Attacker],
            PointBlastHit b => [b.Attacker, .. b.Hit],
            BloodMarkersPlaced b => [b.Source, .. b.Targets],
            MartyrdomTriggered m => [.. m.Hit],
            ChargeDeclared { RedirectedFrom: { } first } c => [c.Model, c.Target, first],
            ChargeDeclared c => [c.Model, c.Target],
            ChargeCompelled c => [c.Model, c.Target],
            ChargeRolled c => [c.Model, c.Target],
            ChargeMoved c => [c.Model, c.Target],
            ChargeCarriedOn c => [c.Model, c.Target],
            ChargeStopped c => [c.Model],
            HitTakenByGuard g => [g.Guard, g.Target],
            TimeSlipped t => [t.Model],
            ClawMoved c => [c.Model],
            ClawsHeld c => [c.Model],
            GutHeld g => [g.Model],
            DiveDeclared d => [d.Model],
            DiveDeclined d => [d.Model],
            DiveRolled d => [d.Model],
            LedgeRolled l => [l.Model],
            CacheAttacked c => [c.Model],
            ReinforcementPlaced r => [r.Model],
            ModelFell f => [f.Model],
            InjuryForeseen f => [f.Target],
            VanishDeclared v => [v.Model],
            ModelVanished v => [v.Model],
            PuppetRolled p => [p.Priest, p.Model],
            PuppetMoved p => [p.Model],
            RallyMoved r => r.Towards is { } towards ? [r.Model, towards] : [r.Model],
            TimeSplit t => [t.Model, t.Target],
            BlessingsSpent b => [b.Model],
            LawPerverted l => [l.Model],
            SpellCast s => [s.Caster, .. s.Paid.Select(p => p.Model).Where(m => m != s.Caster)],
            SpellDeclined s => [s.Caster],
            BloodRained r => [r.Caster, .. r.Targets],
            HexTaken h => [h.Caster, h.Target],
            FiendChosen f => [f.Caster, f.Fiend],
            FiendOrdered f => [f.Fiend],
            CommandEnded c => [c.Fiend],
            GutSpent g => [g.Model],
            RetreatDeclared r => [r.Model],
            RetreatResolved r => [r.Model],
            MeleeAttackDeclared m => [m.Attacker, m.Target],
            MeleeSuccessRolled m => [m.Attacker, m.Target],
            GloriousDeedCompleted { Model: { } model } => [model],
            _ => [],
        };
        return [.. ids.Distinct()];
    }
}
