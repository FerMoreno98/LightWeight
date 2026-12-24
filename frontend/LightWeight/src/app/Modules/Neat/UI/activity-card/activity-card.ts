import { Component, inject, input, OnInit, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ActivityTemplate, MAX_TIMES } from '../../data/neat-api.service';
import { NeatStore } from '../../state/neat.store';

const kcal = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 0 });

/**
 * The activities of the user with a −1 / +1 each, to log them today with one tap. In the home as it is;
 * in the activity page with `manage`, that adds the buttons to edit and delete each one
 */
@Component({
    selector: 'app-activity-card',
    standalone: true,
    imports: [RouterLink],
    templateUrl: './activity-card.html',
    host: { class: 'block' },
})
export class ActivityCard implements OnInit {
    protected readonly store = inject(NeatStore);
    protected readonly maxTimes = MAX_TIMES;

    manage = input(false);
    edited = output<ActivityTemplate>();
    removed = output<ActivityTemplate>();

    ngOnInit(): void {
        // Always: the times of today may be from yesterday, or changed in another device
        void this.store.loadTemplates();
    }

    format(value: number): string {
        return kcal.format(value);
    }
}
