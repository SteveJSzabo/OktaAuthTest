export interface OktaConfiguration {
  issuer: string;
  clientId: string;
  redirectUri: string;
  scopes: string[];
  roleClaimType: string;
  mockMode: boolean;
}

export const oktaConfig: OktaConfiguration = {
  // Real Okta settings (replace with your tenant details if connecting to a real Okta org)
  issuer: 'https://dev-example.okta.com/oauth2/default',
  clientId: '0oaexampleclientid',
  redirectUri: 'http://localhost:4200/login',
  scopes: ['openid', 'profile', 'email', 'groups'],
  roleClaimType: 'groups',
  
  // Set to false to test real Okta integration.
  // Set to true (default) to run in the local simulated Okta playground.
  mockMode: true
};
