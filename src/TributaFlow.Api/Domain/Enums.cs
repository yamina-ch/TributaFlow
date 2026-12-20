namespace TributaFlow.Api.Domain;

public enum Role { Citizen, Agent, Supervisor }

public enum BillStatus { Pending, Paid, Cancelled }

public enum ClaimStatus { Pending, InReview, MissingDocuments, PendingSupervisor, Approved, Rejected, Closed }

public enum ClaimCategory { DuplicatePayment, NotOwner, WrongAmount, WrongData, Other }

public enum DocumentType { PaymentReceipt, PropertyDeed, CadastralCertificate, IdDocument, Other }

public enum Recommendation { RequestDocuments, SendToSupervisor, Reject, ManualReview }

public enum AiDecision { Pending, Approved, Rejected }
