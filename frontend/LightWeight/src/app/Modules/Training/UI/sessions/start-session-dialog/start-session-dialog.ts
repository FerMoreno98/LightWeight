import { Component, effect, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TrainingLocation } from '../../../data/training-api.service';

export interface StartSessionForm {
  motivationLevel: number;
  sleepLevel: number;
  domsLevel: number;
  comments: string | null;
  locationId: string | null;
}

interface LevelField {
  key: 'motivationLevel' | 'sleepLevel' | 'domsLevel';
  label: string;
  hint: string;
}

/** Modal with the questions asked before starting a session (motivation, sleep, soreness and notes) */
@Component({
  selector: 'app-start-session-dialog',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './start-session-dialog.html',
  styleUrl: './start-session-dialog.css',
  host: {
    '(document:keydown.escape)': 'onEscape()',
  },
})
export class StartSessionDialog {
  open = input(false);
  sessionName = input('');
  busy = input(false);
  locations = input<TrainingLocation[]>([]);
  suggestedLocationId = input<string | null>(null);

  confirmed = output<StartSessionForm>();
  cancelled = output<void>();

  readonly levels = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
  readonly fields: LevelField[] = [
    { key: 'motivationLevel', label: 'Motivación', hint: '1 = ninguna · 10 = máxima' },
    { key: 'sleepLevel', label: 'Calidad del sueño', hint: '1 = muy mala · 10 = perfecta' },
    { key: 'domsLevel', label: 'Agujetas', hint: '1 = ninguna · 10 = muchísimas' },
  ];

  values = signal({ motivationLevel: 7, sleepLevel: 7, domsLevel: 3 });
  comments = '';
  locationId = '';

  constructor() {
    // Every time it opens it starts from the default answers and the suggested location
    effect(() => {
      if (this.open()) {
        untracked(() => {
          this.values.set({ motivationLevel: 7, sleepLevel: 7, domsLevel: 3 });
          this.comments = '';
          const suggested = this.suggestedLocationId();
          this.locationId = suggested && this.locations().some(l => l.id === suggested) ? suggested : '';
        });
      }
    });
  }

  select(field: LevelField['key'], level: number) {
    this.values.update(v => ({ ...v, [field]: level }));
  }

  confirm() {
    if (this.busy()) return;
    const comments = this.comments.trim();
    this.confirmed.emit({ ...this.values(), comments: comments || null, locationId: this.locationId || null });
  }

  cancel() {
    if (!this.busy()) this.cancelled.emit();
  }

  onEscape() {
    if (this.open()) this.cancel();
  }
}
