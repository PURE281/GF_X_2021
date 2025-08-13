using System.Linq;
using UnityEngine;
using UnityGameFramework.Runtime;

/// <summary>
/// 战斗单位实体
/// </summary>
public class CombatUnitEntity : EntityBase
{
    public enum CombatFlag
    {
        Player,
        Enemy
    }

    public const string P_DataTableRow = "DataTableRow";
    public const string P_CombatFlag = "CombatFlag";

    private Collider[] m_SearchTargetsBuffer = new Collider[10]; // 预分配数组以减少内存分配
    public int SearchTargetsMaxCount => CombatUnitRow.MaxAttackCount;
    protected CombatFlag CampFlag { get; private set; }
    public CombatUnitTable CombatUnitRow { get; private set; }

    public virtual int Hp { get; protected set; }

    public virtual Vector3 HitPoint => CachedTransform.position + Vector3.up;

    protected override void OnShow(object userData)
    {
        base.OnShow(userData);
        CampFlag = (CombatFlag)Params.Get<VarInt32>(P_CombatFlag).Value;
        gameObject.layer = LayerMask.NameToLayer(CampFlag == CombatFlag.Player ? "Player" : "Enemy");
        CombatUnitRow = Params.Get(P_DataTableRow) as CombatUnitTable;
        Hp = CombatUnitRow.Hp;
    }

    public virtual bool Attack(CombatUnitEntity unit)
    {
        return Attack(unit, CombatUnitRow.Damage);
    }

    internal bool Attack(CombatUnitEntity entity, int damageValue)
    {
        return entity.ApplyDamage(entity, damageValue);
    }

    protected virtual bool ApplyDamage(CombatUnitEntity attacker, int damageValue)
    {
        if (Hp <= 0) return false;
        Hp -= damageValue;
        var hitPoint = HitPoint;
        var bloodFxParms = EntityParams.Create(hitPoint);
        GF.Entity.ShowEffect("Effect/BloodExplosion", bloodFxParms, 1.5f);
        var damageFxParms = EntityParams.Create(hitPoint);
        GF.Entity.ShowPopText(damageFxParms, damageValue.ToString(), hitPoint + Vector3.up, 0.5f, 7);
        if (Hp <= 0)
        {
            OnBeKilled();
            return true;
        }
        return false;
    }

    protected virtual void OnBeKilled()
    {
        GF.Entity.HideEntity(this.Entity);

        if (CampFlag == CombatFlag.Enemy)
        {
            GF.DataModel.GetDataModel<PlayerDataModel>().Coins++;
        }
    }

    internal void SetColor(Color color)
    {
        GetComponent<Renderer>().material.color = color;
    }

    public Collider[] SearchTargets(float radius)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(CachedTransform.position, radius, m_SearchTargetsBuffer, CampFlag == CombatFlag.Player ? LayerMask.GetMask("Enemy") : LayerMask.GetMask("Player"));
        return m_SearchTargetsBuffer.Take(hitCount).ToArray();
    }
}