import { Routes } from "@angular/router";

export const NeatRoutes: Routes = [
    {
        path: '',
        loadComponent: () => import('./UI/activity-page/activity-page').then(m => m.ActivityPage)
    },
];
