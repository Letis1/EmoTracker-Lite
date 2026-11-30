using System;

namespace EmoTracker.Data.Scripting;

public sealed class LuaModelRef(ModelTypeBase target)
{
    readonly ModelTypeBase _target = target;

    public Guid DefinitionId => _target?.DefinitionId ?? Guid.Empty;

    public string DefinitionIdString => DefinitionId.ToString();

    public bool IsEmpty => _target == null;

    public ModelTypeBase Resolve()
    {
        return _target;
    }
}
