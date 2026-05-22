import { Injectable, signal, computed, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { oktaConfig } from './okta.config';

export interface AuthResponse {
  token: string;
  username: string;
  role: string;
}

export interface UserState {
  username: string;
  role: string;
}

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private http = inject(HttpClient);
  private apiUrl = 'http://localhost:5000/api/auth';

  // Signals for state management
  currentUser = signal<UserState | null>(null);
  isLoggedIn = computed(() => this.currentUser() !== null);
  isAdmin = computed(() => this.currentUser()?.role === 'Admin');

  constructor() {
    this.loadUserFromStorage();
  }

  private loadUserFromStorage() {
    const token = localStorage.getItem('token');
    const username = localStorage.getItem('username');
    const role = localStorage.getItem('role');

    if (token && username && role) {
      this.currentUser.set({ username, role });
    }
  }

  register(username: string, password: string, role?: string): Observable<any> {
    return this.http.post(`${this.apiUrl}/register`, { username, password, role });
  }

  login(username: string, password: string): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.apiUrl}/login`, { username, password }).pipe(
      tap(response => {
        localStorage.setItem('token', response.token);
        localStorage.setItem('username', response.username);
        localStorage.setItem('role', response.role);
        
        this.currentUser.set({
          username: response.username,
          role: response.role
        });
      })
    );
  }

  logout() {
    localStorage.removeItem('token');
    localStorage.removeItem('username');
    localStorage.removeItem('role');
    this.currentUser.set(null);
  }

  getToken(): string | null {
    return localStorage.getItem('token');
  }

  // Okta Integration Flow
  loginWithOkta() {
    const state = this.generateRandomString(16);
    const codeVerifier = this.generateRandomString(64);
    
    sessionStorage.setItem('okta_state', state);
    sessionStorage.setItem('okta_code_verifier', codeVerifier);

    if (oktaConfig.mockMode) {
      sessionStorage.setItem('okta_login_type', 'mock');
      // Redirect to local mock Okta IDP login page
      window.location.href = `${window.location.origin}/mock-okta-login?state=${state}`;
      return;
    }

    sessionStorage.setItem('okta_login_type', 'real');
    this.generateCodeChallenge(codeVerifier).then(codeChallenge => {
      const authUrl = new URL(`${oktaConfig.issuer}/v1/authorize`);
      authUrl.searchParams.append('client_id', oktaConfig.clientId);
      authUrl.searchParams.append('response_type', 'code');
      authUrl.searchParams.append('scope', oktaConfig.scopes.join(' '));
      authUrl.searchParams.append('redirect_uri', oktaConfig.redirectUri);
      authUrl.searchParams.append('state', state);
      authUrl.searchParams.append('code_challenge', codeChallenge);
      authUrl.searchParams.append('code_challenge_method', 'S256');

      window.location.href = authUrl.toString();
    });
  }

  handleOktaCallback(code: string, state: string): Observable<any> {
    const savedState = sessionStorage.getItem('okta_state');
    const codeVerifier = sessionStorage.getItem('okta_code_verifier');
    const loginType = sessionStorage.getItem('okta_login_type');

    // Clean up session storage
    sessionStorage.removeItem('okta_state');
    sessionStorage.removeItem('okta_code_verifier');
    sessionStorage.removeItem('okta_login_type');

    if (!code || state !== savedState || !codeVerifier) {
      throw new Error('Invalid Okta authentication state or missing code verifier.');
    }

    if (loginType === 'mock') {
      // Decode the code parameter containing "username|role"
      const parts = decodeURIComponent(code).split('|');
      const mockUsername = parts[0] || 'okta_user';
      const mockRole = parts[1] || 'User';

      // Call local backend endpoint to sign a Mock Okta Token
      return this.http.post<AuthResponse>(`${this.apiUrl}/mock-okta`, {
        username: mockUsername,
        role: mockRole
      }).pipe(
        tap(response => {
          localStorage.setItem('token', response.token);
          localStorage.setItem('username', response.username);
          localStorage.setItem('role', response.role);
          
          this.currentUser.set({
            username: response.username,
            role: response.role
          });
        })
      );
    } else {
      // Real Okta Token Exchange via OIDC Authorization Code Flow with PKCE
      const tokenUrl = `${oktaConfig.issuer}/v1/token`;
      const body = new URLSearchParams();
      body.set('grant_type', 'authorization_code');
      body.set('client_id', oktaConfig.clientId);
      body.set('redirect_uri', oktaConfig.redirectUri);
      body.set('code', code);
      body.set('code_verifier', codeVerifier);

      return this.http.post<any>(tokenUrl, body.toString(), {
        headers: {
          'Content-Type': 'application/x-www-form-urlencoded'
        }
      }).pipe(
        tap(tokenResponse => {
          // Use ID Token (contains profile + custom claims like groups) or Access Token
          const tokenToUse = tokenResponse.id_token || tokenResponse.access_token;
          const claims = this.parseJwt(tokenToUse);
          
          if (!claims) {
            throw new Error('Failed to parse Okta token.');
          }

          const username = claims.name || claims.preferred_username || claims.email || claims.sub || 'Okta User';
          
          let role = 'User';
          const roleClaim = claims[oktaConfig.roleClaimType];
          if (roleClaim) {
            if (Array.isArray(roleClaim)) {
              if (roleClaim.some((g: string) => g.toLowerCase() === 'admin')) {
                role = 'Admin';
              }
            } else if (typeof roleClaim === 'string') {
              if (roleClaim.toLowerCase() === 'admin') {
                role = 'Admin';
              }
            }
          }

          localStorage.setItem('token', tokenToUse);
          localStorage.setItem('username', username);
          localStorage.setItem('role', role);

          this.currentUser.set({ username, role });
        })
      );
    }
  }

  // PKCE Helper Functions
  private generateRandomString(length: number): string {
    const charset = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~';
    let result = '';
    const values = new Uint32Array(length);
    window.crypto.getRandomValues(values);
    for (let i = 0; i < length; i++) {
      result += charset[values[i] % charset.length];
    }
    return result;
  }

  private async generateCodeChallenge(verifier: string): Promise<string> {
    const encoder = new TextEncoder();
    const data = encoder.encode(verifier);
    const hash = await window.crypto.subtle.digest('SHA-256', data);
    return this.base64UrlEncode(hash);
  }

  private base64UrlEncode(arrayBuffer: ArrayBuffer): string {
    const bytes = new Uint8Array(arrayBuffer);
    let binary = '';
    for (let i = 0; i < bytes.byteLength; i++) {
      binary += String.fromCharCode(bytes[i]);
    }
    return btoa(binary)
      .replace(/\+/g, '-')
      .replace(/\//g, '_')
      .replace(/=+$/, '');
  }

  // Lightweight JWT Token Decoder
  private parseJwt(token: string): any {
    try {
      const base64Url = token.split('.')[1];
      const base64 = base64Url.replace(/-/g, '+').replace(/_/g, '/');
      const jsonPayload = decodeURIComponent(
        atob(base64)
          .split('')
          .map(c => '%' + ('00' + c.charCodeAt(0).toString(16)).slice(-2))
          .join('')
      );
      return JSON.parse(jsonPayload);
    } catch (e) {
      return null;
    }
  }
}
