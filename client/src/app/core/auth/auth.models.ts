export type UserRole = 'Manager' | 'Viewer';

export interface AuthResponse {
  accessToken: string;
  expiresAt: string;
}

export interface CurrentUser {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  companyId: string;
  companyName: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface RegisterRequest {
  companyName: string;
  fullName: string;
  email: string;
  password: string;
}

export const ROLE_LABELS: Record<UserRole, string> = {
  Manager: 'Yönetici',
  Viewer: 'Görüntüleyici',
};
