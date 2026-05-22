import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, Validators, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';

@Component({
  selector: 'app-mock-okta-login',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './mock-okta-login.component.html',
  styleUrls: ['./mock-okta-login.component.css']
})
export class MockOktaLoginComponent implements OnInit {
  private fb = inject(FormBuilder);
  private route = inject(ActivatedRoute);
  private router = inject(Router);

  loginForm: FormGroup;
  state = signal<string>('');
  errorMessage = signal<string>('');
  isLoading = signal<boolean>(false);

  constructor() {
    this.loginForm = this.fb.group({
      username: ['okta_admin', [Validators.required, Validators.minLength(3)]],
      role: ['Admin', [Validators.required]]
    });
  }

  ngOnInit() {
    // Capture state query parameter from authentication request redirect
    const stateParam = this.route.snapshot.queryParamMap.get('state');
    if (stateParam) {
      this.state.set(stateParam);
    } else {
      this.errorMessage.set('Security alert: State parameter is missing from authorization request.');
    }
  }

  onSubmit() {
    if (this.loginForm.invalid) {
      this.errorMessage.set('Please provide a valid username.');
      return;
    }

    if (!this.state()) {
      this.errorMessage.set('Cannot proceed: State parameter is missing. Please restart authentication.');
      return;
    }

    this.isLoading.set(true);
    this.errorMessage.set('');

    const { username, role } = this.loginForm.value;

    // Simulate standard network delay of IDP authentication
    setTimeout(() => {
      this.isLoading.set(false);
      
      // Build mock authorization code containing username and role separated by pipe
      const mockCode = encodeURIComponent(`${username}|${role}`);
      
      // Redirect back to our redirectUri (which is /login) with code and state parameters
      this.router.navigate(['/login'], {
        queryParams: {
          code: mockCode,
          state: this.state()
        }
      });
    }, 1200);
  }
}
