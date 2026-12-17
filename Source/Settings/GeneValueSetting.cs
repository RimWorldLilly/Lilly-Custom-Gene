using Verse;

namespace Lilly.CustomGene.Settings
{
    public sealed class GeneValueSetting : IExposable
    {
        public string Key;
        public bool Enabled;
        public float Value;

        public GeneValueSetting() { }
        public GeneValueSetting(string key, float value = 0f)
        {
            Key = key;
            Value = value;
            Enabled = false;
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref Key, "key");
            Scribe_Values.Look(ref Enabled, "enabled", false);
            Scribe_Values.Look(ref Value, "value", 0f);
        }
    }

    public sealed class GeneToggleSetting : IExposable
    {
        public string DefName;
        public bool Enabled;

        public GeneToggleSetting() { }
        public GeneToggleSetting(string defName) { DefName = defName; }
        public void ExposeData()
        {
            Scribe_Values.Look(ref DefName, "defName");
            Scribe_Values.Look(ref Enabled, "enabled", false);
        }
    }

    public sealed class GeneBoolFieldSetting : IExposable
    {
        public string FieldName;
        public bool UseOverride;
        public bool Value;

        public GeneBoolFieldSetting() { }
        public GeneBoolFieldSetting(string fieldName) { FieldName = fieldName; }
        public void ExposeData()
        {
            Scribe_Values.Look(ref FieldName, "fieldName");
            Scribe_Values.Look(ref UseOverride, "useOverride", false);
            Scribe_Values.Look(ref Value, "value", false);
        }
    }
}
