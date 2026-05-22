import { Routes } from '@angular/router';
import { LoginComponent } from './components/login/login.component';
import { ItemsListComponent } from './components/items-list/items-list.component';
import { MockOktaLoginComponent } from './components/mock-okta-login/mock-okta-login.component';
import { authGuard } from './guards/auth.guard';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  { path: 'mock-okta-login', component: MockOktaLoginComponent },
  { path: 'items', component: ItemsListComponent, canActivate: [authGuard] },
  { path: '', redirectTo: 'items', pathMatch: 'full' },
  { path: '**', redirectTo: 'items' }
];
