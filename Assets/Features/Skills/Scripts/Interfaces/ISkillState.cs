using Game.Features.Skills.Model;

namespace Game.Features.Skills.Interfaces
{
    /// <summary>Skill progress snapshot port, used by the save system.</summary>
    public interface ISkillState
    {
        SkillProgressData[] CaptureSkills();

        /// <summary>Replaces all skill progress from a snapshot. A null snapshot means nothing unlocked.</summary>
        void RestoreSkills(SkillProgressData[] data);
    }
}
