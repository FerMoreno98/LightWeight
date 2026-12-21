import { Component, computed, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { ActivatedRoute, Router } from '@angular/router';
import { TrainingStore } from '../../../state/training.store';
import { Set } from '../../../data/training-api.service';
import { TECHNIQUE_LABELS } from '../../shared/cycle-format';
import { muscleGroupLabel } from '../../shared/muscle-groups';
import { ExerciseRun, SuperSetUnit, buildUnits, groupConsecutive, orderedSetIds } from '../../shared/superset';
import { TrainingFlow } from '../../shared/training-flow';

/** Consecutive planned sets of one exercise, with a stable key to select it */
export interface ExerciseSetGroup extends ExerciseRun<Set> {
  key: number;
  exerciseName: string;
}

@Component({
  selector: 'app-session-sets',
  standalone: true,
  imports: [NgTemplateOutlet, CdkDropList, CdkDrag, CdkDragHandle],
  templateUrl: './session-sets.html',
  styleUrl: './session-sets.css',
})
export class SessionSets {
  readonly muscleLabel = muscleGroupLabel;

  private store = inject(TrainingStore);
  private router = inject(Router);
  private route = inject(ActivatedRoute);
  protected flow = inject(TrainingFlow);

  private _isLoadingSets = signal(true);
  isLoading = this._isLoadingSets.asReadonly();
  error = this.store.error;

  Sets = this.store.sets;

  /** Exercises in the planned order (the same exercise planned twice in different places stays twice) */
  groupedSets = computed<ExerciseSetGroup[]>(() =>
    groupConsecutive(this.Sets()).map((run, key) => ({
      ...run,
      key,
      exerciseName: run.sets[0].exerciseName || 'Ejercicio eliminado',
    })));

  /** Exercises on their own and supersets (A, B...), each superset where its first exercise is */
  units = computed<SuperSetUnit<ExerciseSetGroup>[]>(() => buildUnits(this.groupedSets(), g => g.superSetGroupId));

  /** Selection of exercises to join in a superset */
  isSelecting = signal(false);
  selectedKeys = signal<number[]>([]);
  isSavingSuperSet = signal(false);
  /** A superset needs at least two different exercises */
  canCreateSuperSet = computed(() => {
    const selected = this.groupedSets().filter(g => this.selectedKeys().includes(g.key));
    return new globalThis.Set(selected.map(g => g.exerciseId)).size >= 2;
  });

  TemplateId : string | null = '';
  SessionId : string | null = '';

  async ngOnInit(){
    this.TemplateId = this.route.snapshot.paramMap.get('templateid');
    this.SessionId = this.route.snapshot.paramMap.get('sessionid');
    await this.loadSets();
  }

  async loadSets(){
    if (!this.TemplateId || !this.SessionId) return;
    this._isLoadingSets.set(true);
    try {
      await this.store.GetSetsFromASessionTemplate(this.TemplateId, this.SessionId);
    } finally {
      this._isLoadingSets.set(false);
    }
  }

  techniqueLabel(set: Set): string | null {
    return set.technique ? TECHNIQUE_LABELS[set.technique] : null;
  }

  addSet(){
    if (!this.TemplateId || !this.SessionId) return;
    this.router.navigateByUrl(this.flow.exerciseSettings(this.TemplateId, this.SessionId));
  }

  /** Key of the exercise whose new set is being created (null when none) */
  addingToKey = signal<number | null>(null);

  /**
   * Adds one more set to an exercise: a copy of its last set, placed right after it.
   * When the exercise is in a superset the new set joins it too, so it adds one more round
   */
  async addSetToGroup(group: ExerciseSetGroup){
    if (!this.TemplateId || !this.SessionId || this.addingToKey() !== null) return;
    const last = group.sets[group.sets.length - 1];
    const previousIds = new globalThis.Set(this.Sets().map(s => s.id));
    this.addingToKey.set(group.key);
    try {
      const created = await this.store.CreateTemplateSet(
        last.exerciseId,
        this.SessionId,
        last.repetitionRangeMin,
        last.repetitionRangeMax,
        last.technique === 'DropSet',
        last.technique === 'Cluster',
        last.technique === 'MyoRep',
        last.aimMuscleGroups,
        last.expectedRPE,
        1,
        last.technique === 'RestPause'
      );
      if (!created) return;
      await this.store.GetSetsFromASessionTemplate(this.TemplateId, this.SessionId);
      const newSet = this.Sets().find(s => !previousIds.has(s.id));
      if (!newSet) return;

      // The backend appends it at the end of the session: move it right after the last set of the exercise
      const ids = this.Sets().map(s => s.id).filter(id => id !== newSet.id);
      ids.splice(ids.indexOf(last.id) + 1, 0, newSet.id);
      if (!await this.store.ReorderTemplateSets(this.SessionId, ids)) return;

      if (last.superSetGroupId) {
        const superSetIds = this.Sets()
          .filter(s => s.superSetGroupId === last.superSetGroupId)
          .map(s => s.id);
        await this.store.CreateTemplateSuperSet(this.TemplateId, this.SessionId, [...superSetIds, newSet.id]);
      }
    } finally {
      this.addingToKey.set(null);
    }
  }

  selectSet(set: Set){
    if (this.isSelecting() || !this.TemplateId || !this.SessionId) return;
    this.router.navigateByUrl(this.flow.exerciseSettings(this.TemplateId, this.SessionId, set.id));
  }

  async deleteSet(setId: string){
    await this.store.DeleteSetTemplate(setId);
    // Deleting a set may dissolve its superset in the backend, so the sets are reloaded
    await this.store.GetSetsFromASessionTemplate(this.TemplateId!, this.SessionId!);
  }

  async deleteSession(){
    if (!this.SessionId) return;
    const deleted = await this.store.DeleteTemplateSession(this.SessionId);
    if (deleted) {
      this.backToSessions();
    }
  }

  backToSessions(){
    if (!this.TemplateId) return;
    this.router.navigateByUrl(this.flow.templateSessions(this.TemplateId));
  }

  // ---------------------------------------------------------------- Reorder (drag and drop)

  /** True while the new order is being saved: dragging is disabled meanwhile */
  isReordering = signal(false);

  /** Stable identity of a unit for the @for, so the cards are moved instead of redrawn */
  unitKey(unit: SuperSetUnit<ExerciseSetGroup>): string {
    return unit.kind === 'single' ? `set-${unit.item.sets[0].id}` : `superset-${unit.groupId}`;
  }

  /** A unit (an exercise with its sets, or a whole superset) was dropped in another position */
  async onDrop(event: CdkDragDrop<unknown>) {
    if (event.previousIndex === event.currentIndex || !this.SessionId) return;
    const units = [...this.units()];
    moveItemInArray(units, event.previousIndex, event.currentIndex);
    this.isReordering.set(true);
    try {
      await this.store.ReorderTemplateSets(this.SessionId, orderedSetIds(units));
    } finally {
      this.isReordering.set(false);
    }
  }

  // ---------------------------------------------------------------- Supersets

  startSelecting(){
    this.selectedKeys.set([]);
    this.isSelecting.set(true);
  }

  cancelSelecting(){
    this.isSelecting.set(false);
    this.selectedKeys.set([]);
  }

  isSelected(group: ExerciseSetGroup): boolean {
    return this.selectedKeys().includes(group.key);
  }

  toggleSelected(group: ExerciseSetGroup){
    this.selectedKeys.update(keys => keys.includes(group.key) ? keys.filter(k => k !== group.key) : [...keys, group.key]);
  }

  async createSuperSet(){
    if (!this.canCreateSuperSet() || !this.TemplateId || !this.SessionId) return;
    const setIds = this.groupedSets()
      .filter(g => this.selectedKeys().includes(g.key))
      .flatMap(g => g.sets.map(s => s.id));
    this.isSavingSuperSet.set(true);
    try {
      if (await this.store.CreateTemplateSuperSet(this.TemplateId, this.SessionId, setIds)) this.cancelSelecting();
    } finally {
      this.isSavingSuperSet.set(false);
    }
  }

  async separate(groupId: string){
    if (!this.TemplateId || !this.SessionId) return;
    this.isSavingSuperSet.set(true);
    try {
      await this.store.RemoveTemplateSuperSet(this.TemplateId, this.SessionId, groupId);
    } finally {
      this.isSavingSuperSet.set(false);
    }
  }
}
