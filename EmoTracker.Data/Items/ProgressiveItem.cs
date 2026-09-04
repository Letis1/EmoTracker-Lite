using EmoTracker.Core;
using EmoTracker.Data.JSON;
using EmoTracker.Data.Media;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

namespace EmoTracker.Data.Items
{
    public class ProgressiveItem : ItemBase
    {
        public class Stage : CodeProvider
        {
            public ImageReference Icon { get; set; }
            public string Name { get; set; }
        }

        protected List<Stage> StagesInternal = new List<Stage>();
        string mDisabledImageMods;

        private bool _loop;
        public bool Loop
        {
            get => _loop;
            set => SetProperty(ref _loop, value);
        }

        public IEnumerable<Stage> Stages => StagesInternal;

        internal int StageCount => StagesInternal.Count;

        private Stage CurrentStageInstance
        {
            get
            {
                if (StagesInternal.Count > 0)
                    return StagesInternal[CurrentStage];

                return null;
            }
        }

        private int _currentStage;
        public int CurrentStage
        {
            get => _currentStage;
            set
            {
                if (value >= 0 && value < StagesInternal.Count)
                {
                    if (SetProperty(ref _currentStage, value))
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
                Stage disabled = new Stage()
                {
                    Icon = ImageReference.FromImageReference(stage.Icon, mDisabledImageMods ?? DisabledImageFilterSpec)
                };
                StagesInternal.Add(disabled);
            }

            StagesInternal.Add(stage);
            UpdateAppearance();
        }

        protected void UpdateAppearance()
        {
            if (CurrentStageInstance != null)
                Icon = CurrentStageInstance.Icon;
            else
                Icon = null;

            UpdatePotentialIcon();
        }

        protected void UpdatePotentialIcon()
        {
            int idx = CurrentStage;
            if (++idx < StagesInternal.Count)
                PotentialIcon = StagesInternal[idx].Icon;
            else
                PotentialIcon = Icon;
        }

        public override bool CanProvideCode(string code)
        {
            foreach (Stage stage in StagesInternal)
            {
                if (stage.ProvidesCode(code))
                    return true;
            }

            return false;
        }

        public override IEnumerable<string> GetAllProvidedCodes()
        {
            var codes = new HashSet<string>();
            foreach (Stage stage in StagesInternal)
            {
                foreach (string code in stage.ProvidedCodes)
                    codes.Add(code);
            }
            return codes;
        }

        public override uint ProvidesCode(string code)
        {
            if (CurrentStageInstance != null)
            {
                if (CurrentStageInstance.ProvidesCode(code))
                    return 1;
            }

            return 0;
        }

        public override void AdvanceToCode(string code = null)
        {
            if (code != null)
            {
                int currIdx = CurrentStage;
                for (int i = currIdx + 1; i < StagesInternal.Count; ++i)
                {
                    Stage stage = StagesInternal[i];

                    if (stage.ProvidesCode(code))
                    {
                        CurrentStage = i;
                        return;
                    }
                }

                if (Loop)
                {
                    for (int i = 0; i < StagesInternal.Count; ++i)
                    {
                        Stage stage = StagesInternal[i];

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
            int newIdx = CurrentStage + 1;

            if (Loop)
                newIdx = newIdx % StagesInternal.Count;

            if (newIdx < StagesInternal.Count)
                CurrentStage = newIdx;
        }

        public void Downgrade()
        {
            int newIdx = CurrentStage - 1;

            if (Loop)
                newIdx = (newIdx + StagesInternal.Count) % StagesInternal.Count;

            if (newIdx >= 0)
                CurrentStage = newIdx;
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
            mDisabledImageMods = disabledImageModifiers;
        }

        protected override bool Save(JObject data)
        {
            data["stage_index"] = CurrentStage;
            return true;
        }

        protected override bool Load(JObject data)
        {
            int stageIdx = data.GetValue<int>("stage_index", -1);
            int stageCount = StagesInternal.Count;

            if (stageCount == 0)
                return true;

            if (stageIdx < 0 || stageIdx > (stageCount - 1))
                return false;

            CurrentStage = stageIdx;
            return true;
        }
    }
}
