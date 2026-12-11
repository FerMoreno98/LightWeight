import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TrainingLocation } from '../../../data/training-api.service';
import { TrainingStore } from '../../../state/training.store';
import { ConfirmDialog } from '../../../../../Shared/confirm-dialog/confirm-dialog';

/**
 * Manages the user's optional training locations (gyms) from the Profile page.
 * Owned by the Training module on the backend, embedded in Profile like FatSecretCard
 */
@Component({
  selector: 'app-training-locations-card',
  standalone: true,
  imports: [FormsModule, ConfirmDialog],
  templateUrl: './training-locations-card.html',
})
export class TrainingLocationsCard implements OnInit {
  private store = inject(TrainingStore);

  locations = this.store.locations;
  loading = signal(true);
  busy = signal(false);
  error = signal<string | null>(null);

  newName = '';
  editingId = signal<string | null>(null);
  editingName = '';
  deleting = signal<TrainingLocation | null>(null);

  async ngOnInit() {
    try {
      await this.store.GetTrainingLocations();
    } finally {
      this.loading.set(false);
    }
  }

  async add() {
    const trimmed = this.newName.trim();
    if (!trimmed || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    try {
      const err = await this.store.CreateTrainingLocation(trimmed);
      if (err) this.error.set(err);
      else this.newName = '';
    } finally {
      this.busy.set(false);
    }
  }

  startEdit(location: TrainingLocation) {
    this.error.set(null);
    this.editingId.set(location.id);
    this.editingName = location.name;
  }

  cancelEdit() {
    this.editingId.set(null);
    this.editingName = '';
  }

  async saveEdit(location: TrainingLocation) {
    const trimmed = this.editingName.trim();
    if (!trimmed || this.busy()) return;
    if (trimmed === location.name) {
      this.cancelEdit();
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      const err = await this.store.RenameTrainingLocation(location.id, trimmed);
      if (err) this.error.set(err);
      else this.cancelEdit();
    } finally {
      this.busy.set(false);
    }
  }

  askDelete(location: TrainingLocation) {
    this.error.set(null);
    this.deleting.set(location);
  }

  async confirmDelete() {
    const target = this.deleting();
    if (!target || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    try {
      const err = await this.store.DeleteTrainingLocation(target.id);
      if (err) this.error.set(err);
      else if (this.editingId() === target.id) this.cancelEdit();
    } finally {
      this.busy.set(false);
      this.deleting.set(null);
    }
  }
}
