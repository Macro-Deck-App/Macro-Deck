import { ResultResponse } from './common';
import { LocalizedText } from '../../localization/localized-text';

export type DeviceClientType = 'web-client' | 'admin-ui' | 'native' | 'provider' | 'unknown';

export type DeviceFormFactor = 'phone' | 'tablet' | 'desktop' | 'deck' | 'unknown';

export interface Device {
  id: string;
  name: string;
  nameIsCustom: boolean;
  proposedName?: string;
  clientType: DeviceClientType;
  formFactor: DeviceFormFactor;
  platform?: string;
  browser?: string;
  appVersion?: string;
  online: boolean;
  connectionCount: number;
  hasActiveSession: boolean;
  lastSeenAt: string;
  createdAt: string;
  startupProfileId?: string;
  startupProfileName?: string;
  screenSaverEnabled?: boolean;
  screenSaverIdleSeconds?: number;
  screenSaverId?: string;
  screenSaverConfiguration?: string;
  settingsButtonHidden?: boolean;
  pinned?: boolean;

  providerId?: string;
  providerName?: LocalizedText;
  providerDeviceId?: string;
  model?: string;
  manufacturer?: string;
  layoutReference?: string;
  iconVersion?: string;
}

export interface GetDevicesResponse {
  devices: Device[];
}

export interface RenameDeviceRequest {
  name: string;
}

export interface RenameDeviceResponse extends ResultResponse {
  device?: Device;
}

export interface SetDeviceStartupProfileRequest {
  profileId: string | null;
}

export interface SetDeviceStartupProfileResponse extends ResultResponse {
  device?: Device;
}

export interface SetDeviceScreenSaverRequest {
  enabled: boolean;
  idleSeconds: number;
  screenSaverId: string | null;
  configuration: string | null;
}

export interface SetDeviceScreenSaverResponse extends ResultResponse {
  device?: Device;
}

export interface SetDeviceSettingsButtonRequest {
  hidden: boolean;
}

export interface SetDeviceSettingsButtonResponse extends ResultResponse {
  device?: Device;
}

export interface SetDevicePinnedRequest {
  pinned: boolean;
}

export interface SetDevicePinnedResponse extends ResultResponse {
  device?: Device;
}

export interface ShowDeviceScreenSaverResponse extends ResultResponse {}

export interface OpenProfileOnDeviceRequest {
  profileId: string;
}

export interface OpenProfileOnDeviceResponse extends ResultResponse {}

export interface LogoutDeviceResponse extends ResultResponse {}

export interface RemoveDeviceResponse extends ResultResponse {}

export interface DeviceChangedEvent {
  device: Device;
}

export interface DeviceRemovedEvent {
  deviceId: string;
}

export interface DeviceSessionRevokedEvent {}

export interface DeviceScreenSaverChangedEvent {
  enabled: boolean;
  idleSeconds: number;
}

export interface ReportCompanionStateRequest {
  batteryLevelPercent: number | null;
  charging: boolean;
  orientation: string | null;
  screenBrightnessPercent: number | null;
  model: string | null;
  platform: string | null;
  appVersion: string | null;
  capabilities: string[];
  requestableCapabilities: string[];
  inFocus: boolean | null;
}

export interface CompanionCommandEvent {
  command: string;
  requestId?: string;
  url?: string;
  text?: string;
  flashlight?: string;
}

export interface DeviceLoginInfo {
  deviceId?: string;
  deviceSecret?: string;
  clientType?: DeviceClientType;
  proposedName?: string;
  platform?: string;
  browser?: string;
  formFactor?: DeviceFormFactor;
  appVersion?: string;
}

export interface DeviceCredential {
  deviceId: string;
  deviceSecret?: string;
  startupProfileId?: string;
}
