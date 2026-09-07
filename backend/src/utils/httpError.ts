export class HttpError extends Error {
  readonly status: number;
  readonly code: string;

  constructor(status: number, message: string, code = "REQUEST_ERROR") {
    super(message);
    this.name = "HttpError";
    this.status = status;
    this.code = code;
  }
}

export function sanitizeErrorMessage(message: string): string {
  return message
    .replace(/postgres(ql)?:\/\/[^\s]+/gi, "[redacted]")
    .replace(/password=([^\s&]+)/gi, "password=[redacted]")
    .replace(/DATABASE_URL=[^\s]+/gi, "DATABASE_URL=[redacted]");
}
