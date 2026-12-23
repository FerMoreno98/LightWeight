import { Component, signal } from '@angular/core';
import { MeasuresPanel } from '../measures-panel/measures-panel';
import { BodyFatPanel } from '../body-fat-panel/body-fat-panel';
import { PhotosPanel } from '../photos-panel/photos-panel';
import { MEASUREMENT_CONFIGS } from '../measurement-config';
import { MeasurementKind } from '../../data/body-metrics-api.service';
import { BodyMetricsCharts } from '../../../Dashboard/UI/body-metrics-charts/body-metrics-charts';

/** A kind of measurement, direct/AI body fat, progress photos, or the charts with the evolution of all measurements */
export type BodyMetricsTab = MeasurementKind | 'body-fat' | 'photos' | 'evolution';

/**
 * Body measurements of the user: weight, perimeters, skinfolds, body fat %, progress photos, plus their evolution.
 * The charts belong to the Dashboard module (they read its projections) and are embedded here
 */
@Component({
  selector: 'app-body-metrics-page',
  standalone: true,
  imports: [MeasuresPanel, BodyFatPanel, PhotosPanel, BodyMetricsCharts],
  templateUrl: './body-metrics-page.html',
  styleUrl: './body-metrics-page.css',
})
export class BodyMetricsPage {
  readonly configs = MEASUREMENT_CONFIGS;
  selected = signal<BodyMetricsTab>('weights');

  select(tab: BodyMetricsTab) {
    this.selected.set(tab);
  }
}
