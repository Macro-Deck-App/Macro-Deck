export type AccountSessionStatus =
  | 'signedOut'
  | 'signingIn'
  | 'signedIn'
  | 'reauthenticationRequired'
  | 'suspended';

export type AccountSignInFailure = 'denied' | 'expired' | 'unreachable' | 'failed';

export type AccountConnectivity = 'ok' | 'offline';

export interface AccountProfile {
  subject: string;
  displayName: string;
  avatarAvailable: boolean;
  avatarVersion: string | null;
  creatorUsername: string | null;
  roles: string[];
}

export interface GetAccountSessionResponse {
  status: AccountSessionStatus;
  connectivity: AccountConnectivity;
  offlineSince: string | null;
  account: AccountProfile | null;
  lastSuccessfulRefreshUtc: string | null;
  message: string | null;
  signInFailure: AccountSignInFailure | null;
  accountManagementUrl: string;
}

export interface StartAccountSignInResponse {
  verificationUriComplete: string;
  verificationUri: string;
  userCode: string;
  expiresAtUtc: string;
}

export interface AccountSessionChangedNotification {}
