import { Component, inject, signal, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, Validators, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { AuthService } from '../../services/auth.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './login.component.html',
  styleUrls: ['./login.component.css']
})
export class LoginComponent implements OnInit {
  private fb = inject(FormBuilder);
  private authService = inject(AuthService);
  private router = inject(Router);
  private route = inject(ActivatedRoute);

  loginForm: FormGroup;
  isSignUp = signal<boolean>(false);
  errorMessage = signal<string>('');
  successMessage = signal<string>('');
  isLoading = signal<boolean>(false);

  constructor() {
    this.loginForm = this.fb.group({
      username: ['', [Validators.required, Validators.minLength(3)]],
      password: ['', [Validators.required, Validators.minLength(4)]],
      role: ['User'] // Only visible during sign up for testing roles easily
    });
  }

  ngOnInit() {
    // Check if redirect callback contains code and state query params
    const code = this.route.snapshot.queryParamMap.get('code');
    const state = this.route.snapshot.queryParamMap.get('state');

    if (code && state) {
      this.isLoading.set(true);
      this.errorMessage.set('');
      
      this.authService.handleOktaCallback(code, state).subscribe({
        next: () => {
          this.isLoading.set(false);
          this.router.navigate(['/items']);
        },
        error: (err) => {
          this.isLoading.set(false);
          this.errorMessage.set(err.message || 'Okta authentication callback exchange failed.');
          // Remove query params from url so reloading doesn't retry
          this.router.navigate(['/login'], { queryParams: {} });
        }
      });
    }
  }

  toggleMode() {
    this.isSignUp.update(val => !val);
    this.errorMessage.set('');
    this.successMessage.set('');
    this.loginForm.reset({ username: '', password: '', role: 'User' });
  }

  onSubmit() {
    if (this.loginForm.invalid) {
      this.errorMessage.set('Please fill out all fields correctly.');
      return;
    }

    this.isLoading.set(true);
    this.errorMessage.set('');
    this.successMessage.set('');

    const { username, password, role } = this.loginForm.value;

    if (this.isSignUp()) {
      // Sign Up (Register)
      this.authService.register(username, password, role).subscribe({
        next: () => {
          this.isLoading.set(false);
          this.successMessage.set('Registration successful! You can now log in.');
          this.isSignUp.set(false);
          this.loginForm.reset({ username, password: '', role: 'User' });
        },
        error: (err) => {
          this.isLoading.set(false);
          this.errorMessage.set(err.error?.message || 'Registration failed. Try a different username.');
        }
      });
    } else {
      // Sign In (Login)
      this.authService.login(username, password).subscribe({
        next: () => {
          this.isLoading.set(false);
          this.router.navigate(['/items']);
        },
        error: (err) => {
          this.isLoading.set(false);
          this.errorMessage.set(err.error?.message || 'Invalid username or password.');
        }
      });
    }
  }

  onOktaLogin() {
    this.isLoading.set(true);
    this.errorMessage.set('');
    try {
      this.authService.loginWithOkta();
    } catch (err: any) {
      this.isLoading.set(false);
      this.errorMessage.set(err.message || 'Failed to initiate Okta login.');
    }
  }
}
