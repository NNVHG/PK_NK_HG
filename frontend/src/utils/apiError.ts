import axios from 'axios';

export interface ApiErrorDetail {
  message?: unknown;
}

export interface ApiErrorPayload {
  code?: string;
  message?: string;
  errors?: ApiErrorDetail[];
}

export interface ApiErrorResponseLike {
  status?: number;
  data?: ApiErrorPayload;
}

export interface ApiErrorLike {
  code?: string;
  response?: ApiErrorResponseLike;
  message?: string;
}

export function asApiError(error: unknown): ApiErrorLike {
  return typeof error === 'object' && error !== null ? (error as ApiErrorLike) : {};
}

export function isAxiosApiError(error: unknown): boolean {
  return axios.isAxiosError(error);
}

export function getApiErrorResponse(error: unknown): ApiErrorResponseLike | undefined {
  if (axios.isAxiosError(error)) {
    return error.response as ApiErrorResponseLike | undefined;
  }
  return asApiError(error).response;
}

export function getApiErrorStatus(error: unknown): number | undefined {
  return getApiErrorResponse(error)?.status;
}

export function isApiUnavailable(error: unknown): boolean {
  const status = getApiErrorStatus(error);
  if (status !== undefined) return status >= 500 && status < 600;

  const code = asApiError(error).code;
  return code === 'ERR_NETWORK' || code === 'ECONNABORTED' || code === 'ETIMEDOUT';
}

export function getApiErrorCode(error: unknown): string | undefined {
  const code = getApiErrorResponse(error)?.data?.code;
  return typeof code === 'string' ? code : undefined;
}

export function extractApiErrorMessage(error: unknown, fallback: string): string {
  const data = getApiErrorResponse(error)?.data;
  if (Array.isArray(data?.errors)) {
    const messages = data.errors
      .map((item) => (typeof item?.message === 'string' ? item.message : ''))
      .filter(Boolean);
    if (messages.length) return messages.join(' ');
  }
  return typeof data?.message === 'string' && data.message ? data.message : fallback;
}
