import type {
  ApiError,
  AuctionDetail,
  AuctionSummary,
  Bid
} from "./types";

async function request<T>(
  path: string,
  init?: RequestInit
): Promise<T> {
  let response: Response;
  try {
    response = await fetch(path, {
      ...init,
      headers: {
        Accept: "application/json",
        ...(init?.body ? { "Content-Type": "application/json" } : {}),
        ...init?.headers
      }
    });
  } catch {
    throw new Error("Không thể kết nối máy chủ. Hãy kiểm tra backend và thử lại.");
  }

  const body = response.status === 204 ? null : await response.json().catch(() => null);
  if (!response.ok) {
    const apiError = body as ApiError | null;
    const validationMessage = apiError?.errors
      ? Object.values(apiError.errors).flat().join(" ")
      : undefined;
    const message =
      apiError?.error ??
      apiError?.message ??
      validationMessage ??
      apiError?.title ??
      `Yêu cầu thất bại (${response.status}).`;
    const error = new Error(message) as Error & {
      status?: number;
      minimumAllowedBid?: number;
    };
    error.status = response.status;
    error.minimumAllowedBid = apiError?.minimumAllowedBid;
    throw error;
  }

  return body as T;
}

export const auctionApi = {
  getAuctions: () => request<AuctionSummary[]>("/api/auctions"),
  getAuction: (id: string) => request<AuctionDetail>(`/api/auctions/${id}`),
  getBids: (id: string) => request<Bid[]>(`/api/auctions/${id}/bids`),
  placeBid: (id: string, bidderId: string, amount: number) =>
    request<Bid>(`/api/auctions/${id}/bids`, {
      method: "POST",
      body: JSON.stringify({ bidderId, amount })
    }),
  createAuction: (input: {
    productName: string;
    productDescription: string;
    imageUrl: string;
    startingPrice: number;
    sellerId: string;
    startTime: string;
    endTime: string;
  }) =>
    request<AuctionDetail>("/api/auctions", {
      method: "POST",
      body: JSON.stringify(input)
    })
};

export function getErrorMessage(error: unknown): string {
  return error instanceof Error ? error.message : "Đã có lỗi xảy ra.";
}
