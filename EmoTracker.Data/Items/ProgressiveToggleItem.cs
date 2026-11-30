using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Items;

public class ProgressiveToggleItem : ItemBase
{
    public bool SwapActions = false;
    public uint StageCount = 0;

    readonly Dictionary<KeyValuePair<bool, uint>, Stage> _stages = [];

    public class Stage : CodeProvider
    {
        public ImageReference Icon { get; set; }
        public CodeProvider PrivateCodes { get; } = new CodeProvider();
    }

    public bool Active
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                UpdateImage();
            }
        }
    }

    public uint CurrentStage
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                UpdateImage();
            }
        }
    }

    public Stage GetActiveStageForIndex(uint index)
    {
        Stage stageDef;
        return _stages.TryGetValue(new KeyValuePair<bool, uint>(true, index), out stageDef) ? stageDef : null;
    }

    public void AddStage(uint stage, Stage stageDef, ImageReference disabledImage = null)
    {
        StageCount = Math.Max(StageCount, stage + 1);

        disabledImage = disabledImage ?? ImageReference.FromImageReference(stageDef.Icon, DisabledImageFilterSpec);

        _stages[new KeyValuePair<bool, uint>(false, stage)] = new Stage() { Icon = disabledImage };
        _stages[new KeyValuePair<bool, uint>(true, stage)] = stageDef;

        UpdateImage();
    }

    public override bool CanProvideCode(string code)
    {
        foreach (var stage in _stages.Values)
        {
            if (stage != null && stage.ProvidesCode(code)) { return true; }
        }

        return false;
    }

    public override IEnumerable<string> GetAllProvidedCodes()
    {
        var codes = new HashSet<string>();
        foreach (var stage in _stages.Values)
        {
            if (stage != null)
            {
                foreach (var code in stage.ProvidedCodes)
                {
                    codes.Add(code);
                }
            }
        }

        return codes;
    }

    public override uint ProvidesCode(string code)
    {
        Stage stageDef;
        if (_stages.TryGetValue(new KeyValuePair<bool, uint>(Active, CurrentStage), out stageDef))
        {
            if (stageDef.ProvidesCode(code)) { return 1; }
        }

        return 0;
    }

    public override void AdvanceToCode(string code = null)
    {
        Active = true;
        UpdateImage();
    }

    public void Advance()
    {
        CurrentStage = (CurrentStage + 1) % StageCount;
        UpdateImage();
    }

    public void AdvanceToPrivateCode(string code = null)
    {
        if (string.IsNullOrWhiteSpace(code)) { return; }

        if (StageCount > 0)
        {
            var currStage = (int)CurrentStage;

            for (var fwd = currStage + 1; fwd < StageCount; ++fwd)
            {
                var candidate = _stages[new KeyValuePair<bool, uint>(true, (uint)fwd)];
                if (candidate.PrivateCodes.ProvidesCode(code) || candidate.ProvidesCode(code))
                {
                    CurrentStage = (uint)fwd;
                    UpdateImage();
                    return;
                }
            }

            for (var bkwd = currStage - 1; bkwd >= 0; --bkwd)
            {
                var candidate = _stages[new KeyValuePair<bool, uint>(true, (uint)bkwd)];
                if (candidate.PrivateCodes.ProvidesCode(code) || candidate.ProvidesCode(code))
                {
                    CurrentStage = (uint)bkwd;
                    UpdateImage();
                    return;
                }
            }
        }
    }

    public override void OnLeftClick()
    {
        if (!SwapActions)
        {
            Active = !Active;
        }
        else
        {
            Advance();
        }
    }

    public override void OnRightClick()
    {
        if (SwapActions)
        {
            Active = !Active;
        }
        else
        {
            Advance();
        }
    }

    protected void UpdateImage()
    {
        Stage stageDef;
        if (_stages.TryGetValue(new KeyValuePair<bool, uint>(Active, CurrentStage), out stageDef))
        {
            Icon = stageDef.Icon;
        }

        Stage activeStageDef;
        if (_stages.TryGetValue(new KeyValuePair<bool, uint>(true, CurrentStage), out activeStageDef))
        {
            PotentialIcon = activeStageDef.Icon;
        }
    }

    protected override bool Save(JObject data)
    {
        data["stage_index"] = CurrentStage;
        data["active"] = Active;

        return true;
    }

    protected override bool Load(JObject data)
    {
        var stageIdx = data.GetValue<int>("stage_index", -1);

        if (stageIdx < 0 || stageIdx > (StageCount - 1)) { return false; }

        CurrentStage = (uint)stageIdx;
        Active = data.GetValue<bool>("active", Active);

        UpdateImage();

        return true;
    }
}
