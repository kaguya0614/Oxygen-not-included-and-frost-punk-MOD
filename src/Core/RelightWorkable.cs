using System;

namespace FrostHearth.Core
{
    /// <summary>
    /// Shared workable chore allowing a Duplicant to manually relight an extinguished flame.
    /// </summary>
    public sealed class RelightWorkable : Workable
    {
        private Chore activeChore;
        public System.Action OnRelit;

        public bool HasActiveChore => activeChore != null;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            workTime = 2.5f;
            showProgressBar = true;
            resetProgressOnStop = true;
            synchronizeAnims = false;
            faceTargetWhenWorking = true;
            workLayer = Grid.SceneLayer.BuildingUse;

            var anim = Assets.GetAnim("anim_use_remote_kanim");
            if (anim != null)
            {
                overrideAnims = new[] { anim };
            }
        }

        public void EnsureRelightChore()
        {
            if (activeChore != null || !isSpawned)
                return;

            activeChore = new WorkChore<RelightWorkable>(
                Db.Get().ChoreTypes.Toggle,
                this,
                chore_provider: null,
                run_until_complete: true,
                on_complete: null,
                on_begin: null,
                on_end: null,
                allow_in_red_alert: true,
                schedule_block: null,
                ignore_schedule_block: false,
                only_when_operational: false,
                override_anims: null,
                is_preemptable: false,
                allow_in_context_menu: true,
                allow_prioritization: true,
                priority_class: PriorityScreen.PriorityClass.basic,
                priority_class_value: 5,
                ignore_building_assignment: false,
                add_to_daily_report: true);
        }

        public void CancelRelightChore(string reason = "Cancelled")
        {
            if (activeChore != null)
            {
                activeChore.Cancel(reason);
                activeChore = null;
            }
        }

        protected override void OnCompleteWork(WorkerBase worker)
        {
            base.OnCompleteWork(worker);
            activeChore = null;
            OnRelit?.Invoke();
        }

        protected override void OnCleanUp()
        {
            CancelRelightChore("CleanUp");
            base.OnCleanUp();
        }
    }
}
