using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace EmoTracker.Data.Items;

public class ProgressiveItem : ItemBase
{
    public class Stage : CodeProvider
    {
        public ImageReference Icon { get; set; }
        public string Name { get; set; }
    }

    protected List<Stage> StagesInternal = [];
    string _disabledImageMods;

    public bool Loop
    {
        get;
        set => SetProperty(ref field, value);
    }

    public IEnumerable<Stage> Stages => StagesInternal;

    internal int StageCount => StagesInternal.Count;

    Stage CurrentStageInstance
    {
        get { return StagesInternal.Count > 0 ? StagesInternal[CurrentStage] : null; }
    }

    public int CurrentStage
    {
        get;
        set
        {
            if (value >= 0 && value < StagesInternal.Count)
            {
                if (SetProperty(ref field, value))
                {
                    NotifyPropertyChanged("CurrentStageInstance");
                    UpdateAppearance();
                }
            }
        }
    }

    public void AddStage(Stage stage, bool enableDisabledStage)
    {
        if (StagesInternal.Count == 0 && enableDisabledStage)
        {
            var disabled = new Stage()
            {
                Icon = ImageReference.FromImageReference(stage.Icon, _disabledImageMods ?? DisabledImageFilterSpec),
            };
            StagesInternal.Add(disabled);
        }

        StagesInternal.Add(stage);
        UpdateAppearance();
    }

    protected void UpdateAppearance()
    {
        if (CurrentStageInstance != null)
        {
            Icon = CurrentStageInstance.Icon;
        }
        else
        {
            Icon = null;
        }

        UpdatePotentialIcon();
    }

    protected void UpdatePotentialIcon()
    {
        var idx = CurrentStage;
        if (++idx < StagesInternal.Count)
        {
            PotentialIcon = StagesInternal[idx].Icon;
        }
        else
        {
            PotentialIcon = Icon;
        }
    }

    public override bool CanProvideCode(string code)
    {
        foreach (var stage in StagesInternal)
        {
            if (stage.ProvidesCode(code)) { return true; }
        }

        return false;
    }

    public override IEnumerable<string> GetAllProvidedCodes()
    {
        var codes = new HashSet<string>();
        foreach (var stage in StagesInternal)
        {
            foreach (var code in stage.ProvidedCodes)
            {
                codes.Add(code);
            }
        }

        return codes;
    }

    public override uint ProvidesCode(string code)
    {
        if (CurrentStageInstance != null)
        {
            if (CurrentStageInstance.ProvidesCode(code)) { return 1; }
        }

        return 0;
    }

    public override void AdvanceToCode(string code = null)
    {
        if (code != null)
        {
            var currIdx = CurrentStage;
            for (var i = currIdx + 1; i < StagesInternal.Count; ++i)
            {
                var stage = StagesInternal[i];

                if (stage.ProvidesCode(code))
                {
                    CurrentStage = i;
                    return;
                }
            }

            if (Loop)
            {
                for (var i = 0; i < StagesInternal.Count; ++i)
                {
                    var stage = StagesInternal[i];

                    if (stage.ProvidesCode(code))
                    {
                        CurrentStage = i;
                        return;
                    }
                }
            }
        }

        Advance();
    }

    public void Advance()
    {
        var newIdx = CurrentStage + 1;

        if (Loop)
        {
            newIdx = newIdx % StagesInternal.Count;
        }

        if (newIdx < StagesInternal.Count)
        {
            CurrentStage = newIdx;
        }
    }

    public void Downgrade()
    {
        var newIdx = CurrentStage - 1;

        if (Loop)
        {
            newIdx = (newIdx + StagesInternal.Count) % StagesInternal.Count;
        }

        if (newIdx >= 0)
        {
            CurrentStage = newIdx;
        }
    }

    public override void OnLeftClick()
    {
        Advance();
    }

    public override void OnRightClick()
    {
        Downgrade();
    }

    internal void InitializePack(bool loop, string disabledImageModifiers)
    {
        Loop = loop;
        _disabledImageMods = disabledImageModifiers;
    }

    protected override bool Save(JObject data)
    {
        data["stage_index"] = CurrentStage;
        return true;
    }

    protected override bool Load(JObject data)
    {
        var stageIdx = data.GetValue<int>("stage_index", -1);
        var stageCount = StagesInternal.Count;

        if (stageCount == 0) { return true; }

        if (stageIdx < 0 || stageIdx > (stageCount - 1)) { return false; }

        CurrentStage = stageIdx;
        return true;
    }
}
