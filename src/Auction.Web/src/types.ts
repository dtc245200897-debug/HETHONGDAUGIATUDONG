export interface AuctionSummary {
  id: string;
  productId: string;
  productName: string;
  startTime: string;
  endTime: string;
  currentPrice: number;
  status: string;
}

export interface AuctionDetail {
  id: string;
  product: {
    id: string;
    name: string;
    description: string | null;
    imageUrl: string | null;
    startingPrice: number;
    sellerId: string;
  };
  startTime: string;
  endTime: string;
  currentPrice: number;
  status: string;
  winnerId: string | null;
}

export interface Bid {
  id: string;
  auctionId: string;
  bidderId: string;
  bidderName: string;
  amount: number;
  createdAt: string;
  status: string;
}

export interface BidPlacedUpdate {
  auctionId: string;
  bidId: string;
  bidderId: string;
  bidderName: string;
  amount: number;
  currentPrice: number;
  createdAt: string;
}

export interface AuctionEndedUpdate {
  auctionId: string;
  winnerId: string | null;
  endedAt: string;
}

export interface ApiError {
  status?: number;
  error?: string;
  message?: string;
  minimumAllowedBid?: number;
  title?: string;
  errors?: Record<string, string[]>;
}
