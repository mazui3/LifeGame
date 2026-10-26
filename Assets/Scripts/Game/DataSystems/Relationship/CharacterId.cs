// 游戏里4个可建立关系的角色。枚举值 = RelationshipModel 的 key / DataEffect.Target 用的角色id。
// 枚举名与 ScriptedDialog 的 npcName(speakerKey) 一致，方便 string <-> id 互转(见 RelationshipSystem.ResolveCharacter)。
// 角色少，手写枚举不走 Luban；配表里按 Target 整数引用即可(Alice=1/Bob=2/Carol=3/Victor=4)
public enum CharacterId
{
    None = 0,
    Alice = 1,
    Bob = 2,
    Carol = 3,
    Victor = 4,
}
