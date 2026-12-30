import {Routes} from '@angular/router';
import {HomeComponent} from "./home/home.component";
import {JoinComponent} from "./join/join.component";
import {homeGuard} from "./shared/guards/home.guard";
import {createGameGuard} from "./shared/guards/create-game.guard";
import {playGameGuard} from "./shared/guards/play-game.guard";

// The builder and the table load when they are opened: the first page stays small.
export const routes: Routes = [
  {path: 'home', component: HomeComponent, canActivate: [homeGuard]},
  {path: 'create', loadComponent: () => import('./create-game/create-game.component').then(m => m.CreateGameComponent), canActivate: [createGameGuard]},
  {path: 'play', loadComponent: () => import('./play-game/play-game.component').then(m => m.PlayGameComponent), canActivate: [playGameGuard]},
  // v0.62: the owner's page (behind a sign-in; players never need it)
  {path: 'manage', loadComponent: () => import('./manage/manage.component').then(m => m.ManageComponent)},
  {path: 'manage/:part', loadComponent: () => import('./manage/manage.component').then(m => m.ManageComponent)},
  {path: 'what-we-keep', loadComponent: () => import('./what-we-keep/what-we-keep.component').then(m => m.WhatWeKeepComponent)},
  {path: 'join/:roomId', component: JoinComponent},
  {path: '', redirectTo: '/home', pathMatch: 'full'},
  {path: '**', redirectTo: '/home'}
];

