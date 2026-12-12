/* eslint-disable */
/* tslint:disable */
// @ts-nocheck
/*
 * ---------------------------------------------------------------
 * ## THIS FILE WAS GENERATED VIA SWAGGER-TYPESCRIPT-API        ##
 * ##                                                           ##
 * ## AUTHOR: acacode                                           ##
 * ## SOURCE: https://github.com/acacode/swagger-typescript-api ##
 * ---------------------------------------------------------------
 */

export enum Role {
  Employee = "Employee",
  Accountant = "Accountant",
  SystemOwner = "SystemOwner",
}

export enum TransferRequestStatus {
  Pending = "Pending",
  Approved = "Approved",
  Rejected = "Rejected",
}

export enum HolidayRequestStatus {
  Pending = "Pending",
  Approved = "Approved",
  Rejected = "Rejected",
  CancellationRequested = "CancellationRequested",
  Cancelled = "Cancelled",
}

export interface ContractResponseDto {
  /** @format guid */
  id?: string;
  /** @format guid */
  userId?: string;
  /** @format decimal */
  fte?: number;
  /** @format date */
  validFrom?: string;
  /** @format date */
  validTo?: string | null;
  workSchedules?: WorkScheduleResponseDto[];
}

export interface WorkScheduleResponseDto {
  /** @format guid */
  id?: string;
  /** @format guid */
  contractId?: string;
  /** @format int32 */
  weekday?: number;
  /** @format decimal */
  hours?: number;
}

export interface CreateContractDto {
  /** @format guid */
  userId?: string;
  /** @format decimal */
  fte?: number;
  /** @format date */
  validFrom?: string;
  /** @format date */
  validTo?: string | null;
  workSchedules?: UpsertWorkScheduleDto[];
}

export interface UpsertWorkScheduleDto {
  /** @format int32 */
  weekday?: number;
  /** @format decimal */
  hours?: number;
}

export interface UpdateContractDto {
  /** @format decimal */
  fte?: number;
  /** @format date */
  validFrom?: string;
  /** @format date */
  validTo?: string | null;
  workSchedules?: UpsertWorkScheduleDto[];
}

export interface HolidayBalanceResponseDto {
  /** @format guid */
  userId?: string;
  periods?: HolidayPeriodBalanceDto[];
}

export interface HolidayPeriodBalanceDto {
  /** @format guid */
  periodId?: string;
  agreementTitle?: string;
  /** @format date */
  earningStart?: string;
  /** @format date */
  earningEnd?: string;
  /** @format date */
  usageStart?: string;
  /** @format date */
  usageEnd?: string;
  /** @format decimal */
  totalAccruedHours?: number;
  /** @format decimal */
  transferredHours?: number;
  /** @format decimal */
  usedHours?: number;
  /** @format decimal */
  availableHours?: number;
  isProjected?: boolean;
}

export interface HolidayRequestResponseDto {
  /** @format guid */
  id?: string;
  /** @format guid */
  userId?: string;
  /** @format guid */
  balanceId?: string;
  /** @format date */
  startDate?: string;
  /** @format date */
  endDate?: string;
  /** @format decimal */
  hoursDeducted?: number;
  isMainHoliday?: boolean;
  status?: HolidayRequestStatus;
  /** @format date-time */
  createdAt?: string;
  /** @format guid */
  reviewedById?: string | null;
  /** @format date-time */
  reviewedAt?: string | null;
}

export interface CreateHolidayRequestDto {
  /** @format guid */
  balanceId?: string;
  /** @format date */
  startDate?: string;
  /** @format date */
  endDate?: string;
}

export interface TeamCalendarEntryDto {
  /** @format guid */
  id?: string;
  /** @format guid */
  userId?: string;
  employeeName?: string;
  /** @format date */
  startDate?: string;
  /** @format date */
  endDate?: string;
  status?: HolidayRequestStatus;
}

export interface HolidayTransferResponseDto {
  /** @format guid */
  id?: string;
  /** @format guid */
  userId?: string;
  /** @format guid */
  fromBalanceId?: string;
  /** @format guid */
  toBalanceId?: string | null;
  /** @format decimal */
  hours?: number;
  status?: TransferRequestStatus;
  /** @format date-time */
  createdAt?: string;
}

export interface TransferHolidayDaysDto {
  /** @format guid */
  employeeId?: string;
  /** @format guid */
  fromPeriodId?: string;
  /** @format guid */
  toPeriodId?: string;
  /** @format decimal */
  hours?: number;
}

export interface VacationAgreementResponseDto {
  /** @format guid */
  id?: string;
  title?: string;
  isMandatory?: boolean;
  isOffered?: boolean;
  details?: VacationDetailDto[];
}

export interface VacationDetailDto {
  /** @format guid */
  id?: string;
  /** @format date */
  validFrom?: string;
  /** @format date */
  validTo?: string | null;
  unit?: string | null;
  /** @format decimal */
  rate?: number | null;
  /** @format int32 */
  earningStartDay?: number | null;
  /** @format int32 */
  earningStartMonth?: number | null;
  /** @format int32 */
  earningEndDay?: number | null;
  /** @format int32 */
  earningEndMonth?: number | null;
  /** @format int32 */
  earningEndOffset?: number | null;
  /** @format int32 */
  usageStartDay?: number | null;
  /** @format int32 */
  usageStartMonth?: number | null;
  /** @format int32 */
  usageEndDay?: number | null;
  /** @format int32 */
  usageEndMonth?: number | null;
  /** @format int32 */
  usageEndOffset?: number | null;
}

export interface CreateVacationAgreementDto {
  title?: string;
  isMandatory?: boolean;
  unit?: string | null;
  /** @format decimal */
  rate?: number | null;
  /** @format int32 */
  earningStartDay?: number | null;
  /** @format int32 */
  earningStartMonth?: number | null;
  /** @format int32 */
  earningEndDay?: number | null;
  /** @format int32 */
  earningEndMonth?: number | null;
  /** @format int32 */
  earningEndOffset?: number | null;
  /** @format int32 */
  usageStartDay?: number | null;
  /** @format int32 */
  usageStartMonth?: number | null;
  /** @format int32 */
  usageEndDay?: number | null;
  /** @format int32 */
  usageEndMonth?: number | null;
  /** @format int32 */
  usageEndOffset?: number | null;
  /** @format date */
  validFrom?: string;
}

export interface UpdateVacationAgreementDto {
  title?: string;
  isOffered?: boolean;
  isMandatory?: boolean;
  unit?: string | null;
  /** @format decimal */
  rate?: number | null;
  /** @format int32 */
  earningStartDay?: number | null;
  /** @format int32 */
  earningStartMonth?: number | null;
  /** @format int32 */
  earningEndDay?: number | null;
  /** @format int32 */
  earningEndMonth?: number | null;
  /** @format int32 */
  earningEndOffset?: number | null;
  /** @format int32 */
  usageStartDay?: number | null;
  /** @format int32 */
  usageStartMonth?: number | null;
  /** @format int32 */
  usageEndDay?: number | null;
  /** @format int32 */
  usageEndMonth?: number | null;
  /** @format int32 */
  usageEndOffset?: number | null;
  /** @format date */
  validFrom?: string;
}

export interface ClosedDayDto {
  /** @format guid */
  id?: string;
  /** @format date */
  date?: string;
  name?: string;
  isManual?: boolean;
}

export interface UpsertClosedDayDto {
  /** @format date */
  date?: string;
  name?: string;
}

export interface AuthResponseDto {
  /** @format guid */
  id?: string;
  firstName?: string;
  lastName?: string;
  email?: string;
  role?: Role;
  token?: string;
  mustChangePassword?: boolean;
}

export interface ProblemDetails {
  type?: string | null;
  title?: string | null;
  /** @format int32 */
  status?: number | null;
  detail?: string | null;
  instance?: string | null;
  [key: string]: any;
}

export interface LoginRequestDto {
  email?: string;
  password?: string;
}

export interface ChangePasswordRequestDto {
  currentPassword?: string;
  newPassword?: string;
}

export interface UserResponseDto {
  /** @format guid */
  id?: string;
  firstName?: string;
  lastName?: string;
  email?: string;
  role?: Role;
}

export interface UpdateUserRequestDto {
  firstName?: string;
  lastName?: string;
  email?: string;
}

export interface CreateUserRequestDto {
  firstName?: string;
  lastName?: string;
  email?: string;
  password?: string;
  role?: Role;
}

export interface ResetPasswordRequestDto {
  temporaryPassword?: string;
}

export type QueryParamsType = Record<string | number, any>;
export type ResponseFormat = keyof Omit<Body, "body" | "bodyUsed">;

export interface FullRequestParams extends Omit<RequestInit, "body"> {
  /** set parameter to `true` for call `securityWorker` for this request */
  secure?: boolean;
  /** request path */
  path: string;
  /** content type of request body */
  type?: ContentType;
  /** query params */
  query?: QueryParamsType;
  /** format of response (i.e. response.json() -> format: "json") */
  format?: ResponseFormat;
  /** request body */
  body?: unknown;
  /** base url */
  baseUrl?: string;
  /** request cancellation token */
  cancelToken?: CancelToken;
}

export type RequestParams = Omit<
  FullRequestParams,
  "body" | "method" | "query" | "path"
>;

export interface ApiConfig<SecurityDataType = unknown> {
  baseUrl?: string;
  baseApiParams?: Omit<RequestParams, "baseUrl" | "cancelToken" | "signal">;
  securityWorker?: (
    securityData: SecurityDataType | null,
  ) => Promise<RequestParams | void> | RequestParams | void;
  customFetch?: typeof fetch;
}

export interface HttpResponse<D extends unknown, E extends unknown = unknown>
  extends Response {
  data: D;
  error: E;
}

type CancelToken = Symbol | string | number;

export enum ContentType {
  Json = "application/json",
  JsonApi = "application/vnd.api+json",
  FormData = "multipart/form-data",
  UrlEncoded = "application/x-www-form-urlencoded",
  Text = "text/plain",
}

export class HttpClient<SecurityDataType = unknown> {
  public baseUrl: string = "http://localhost:5154";
  private securityData: SecurityDataType | null = null;
  private securityWorker?: ApiConfig<SecurityDataType>["securityWorker"];
  private abortControllers = new Map<CancelToken, AbortController>();
  private customFetch = (...fetchParams: Parameters<typeof fetch>) =>
    fetch(...fetchParams);

  private baseApiParams: RequestParams = {
    credentials: "same-origin",
    headers: {},
    redirect: "follow",
    referrerPolicy: "no-referrer",
  };

  constructor(apiConfig: ApiConfig<SecurityDataType> = {}) {
    Object.assign(this, apiConfig);
  }

  public setSecurityData = (data: SecurityDataType | null) => {
    this.securityData = data;
  };

  protected encodeQueryParam(key: string, value: any) {
    const encodedKey = encodeURIComponent(key);
    return `${encodedKey}=${encodeURIComponent(typeof value === "number" ? value : `${value}`)}`;
  }

  protected addQueryParam(query: QueryParamsType, key: string) {
    return this.encodeQueryParam(key, query[key]);
  }

  protected addArrayQueryParam(query: QueryParamsType, key: string) {
    const value = query[key];
    return value.map((v: any) => this.encodeQueryParam(key, v)).join("&");
  }

  protected toQueryString(rawQuery?: QueryParamsType): string {
    const query = rawQuery || {};
    const keys = Object.keys(query).filter(
      (key) => "undefined" !== typeof query[key],
    );
    return keys
      .map((key) =>
        Array.isArray(query[key])
          ? this.addArrayQueryParam(query, key)
          : this.addQueryParam(query, key),
      )
      .join("&");
  }

  protected addQueryParams(rawQuery?: QueryParamsType): string {
    const queryString = this.toQueryString(rawQuery);
    return queryString ? `?${queryString}` : "";
  }

  private contentFormatters: Record<ContentType, (input: any) => any> = {
    [ContentType.Json]: (input: any) =>
      input !== null && (typeof input === "object" || typeof input === "string")
        ? JSON.stringify(input)
        : input,
    [ContentType.JsonApi]: (input: any) =>
      input !== null && (typeof input === "object" || typeof input === "string")
        ? JSON.stringify(input)
        : input,
    [ContentType.Text]: (input: any) =>
      input !== null && typeof input !== "string"
        ? JSON.stringify(input)
        : input,
    [ContentType.FormData]: (input: any) => {
      if (input instanceof FormData) {
        return input;
      }

      return Object.keys(input || {}).reduce((formData, key) => {
        const property = input[key];
        formData.append(
          key,
          property instanceof Blob
            ? property
            : typeof property === "object" && property !== null
              ? JSON.stringify(property)
              : `${property}`,
        );
        return formData;
      }, new FormData());
    },
    [ContentType.UrlEncoded]: (input: any) => this.toQueryString(input),
  };

  protected mergeRequestParams(
    params1: RequestParams,
    params2?: RequestParams,
  ): RequestParams {
    return {
      ...this.baseApiParams,
      ...params1,
      ...(params2 || {}),
      headers: {
        ...(this.baseApiParams.headers || {}),
        ...(params1.headers || {}),
        ...((params2 && params2.headers) || {}),
      },
    };
  }

  protected createAbortSignal = (
    cancelToken: CancelToken,
  ): AbortSignal | undefined => {
    if (this.abortControllers.has(cancelToken)) {
      const abortController = this.abortControllers.get(cancelToken);
      if (abortController) {
        return abortController.signal;
      }
      return void 0;
    }

    const abortController = new AbortController();
    this.abortControllers.set(cancelToken, abortController);
    return abortController.signal;
  };

  public abortRequest = (cancelToken: CancelToken) => {
    const abortController = this.abortControllers.get(cancelToken);

    if (abortController) {
      abortController.abort();
      this.abortControllers.delete(cancelToken);
    }
  };

  public request = async <T = any, E = any>({
    body,
    secure,
    path,
    type,
    query,
    format,
    baseUrl,
    cancelToken,
    ...params
  }: FullRequestParams): Promise<HttpResponse<T, E>> => {
    const secureParams =
      ((typeof secure === "boolean" ? secure : this.baseApiParams.secure) &&
        this.securityWorker &&
        (await this.securityWorker(this.securityData))) ||
      {};
    const requestParams = this.mergeRequestParams(params, secureParams);
    const queryString = query && this.toQueryString(query);
    const payloadFormatter = this.contentFormatters[type || ContentType.Json];
    const responseFormat = format || requestParams.format;

    return this.customFetch(
      `${baseUrl || this.baseUrl || ""}${path}${queryString ? `?${queryString}` : ""}`,
      {
        ...requestParams,
        headers: {
          ...(requestParams.headers || {}),
          ...(type && type !== ContentType.FormData
            ? { "Content-Type": type }
            : {}),
        },
        signal:
          (cancelToken
            ? this.createAbortSignal(cancelToken)
            : requestParams.signal) || null,
        body:
          typeof body === "undefined" || body === null
            ? null
            : payloadFormatter(body),
      },
    ).then(async (response) => {
      const r = response as HttpResponse<T, E>;
      r.data = null as unknown as T;
      r.error = null as unknown as E;

      const responseToParse = responseFormat ? response.clone() : response;
      const data = !responseFormat
        ? r
        : await responseToParse[responseFormat]()
            .then((data) => {
              if (r.ok) {
                r.data = data;
              } else {
                r.error = data;
              }
              return r;
            })
            .catch((e) => {
              r.error = e;
              return r;
            });

      if (cancelToken) {
        this.abortControllers.delete(cancelToken);
      }

      if (!response.ok) throw data;
      return data;
    });
  };
}

/**
 * @title My Title
 * @version 1.0.0
 * @baseUrl http://localhost:5154
 */
export class Api<
  SecurityDataType extends unknown,
> extends HttpClient<SecurityDataType> {
  api = {
    /**
     * No description
     *
     * @tags Contracts
     * @name ContractsGetContracts
     * @request GET:/api/Contracts/GetContracts
     * @secure
     */
    contractsGetContracts: (
      query?: {
        /** @format guid */
        userId?: string | null;
      },
      params: RequestParams = {},
    ) =>
      this.request<ContractResponseDto[], any>({
        path: `/api/Contracts/GetContracts`,
        method: "GET",
        query: query,
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Contracts
     * @name ContractsCreateContract
     * @request POST:/api/Contracts/CreateContract
     * @secure
     */
    contractsCreateContract: (
      data: CreateContractDto,
      params: RequestParams = {},
    ) =>
      this.request<ContractResponseDto, any>({
        path: `/api/Contracts/CreateContract`,
        method: "POST",
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Contracts
     * @name ContractsUpdateContract
     * @request PUT:/api/Contracts/UpdateContract
     * @secure
     */
    contractsUpdateContract: (
      data: UpdateContractDto,
      query?: {
        /** @format guid */
        id?: string;
      },
      params: RequestParams = {},
    ) =>
      this.request<ContractResponseDto, any>({
        path: `/api/Contracts/UpdateContract`,
        method: "PUT",
        query: query,
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Contracts
     * @name ContractsDeleteContract
     * @request DELETE:/api/Contracts/DeleteContract
     * @secure
     */
    contractsDeleteContract: (
      query?: {
        /** @format guid */
        id?: string;
      },
      params: RequestParams = {},
    ) =>
      this.request<boolean, any>({
        path: `/api/Contracts/DeleteContract`,
        method: "DELETE",
        query: query,
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Holiday
     * @name HolidayGetBalance
     * @request GET:/api/Holiday/balance
     * @secure
     */
    holidayGetBalance: (
      query?: {
        /** @format guid */
        userId?: string | null;
        /** @format date */
        asOfDate?: string | null;
      },
      params: RequestParams = {},
    ) =>
      this.request<HolidayBalanceResponseDto, any>({
        path: `/api/Holiday/balance`,
        method: "GET",
        query: query,
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Holiday
     * @name HolidayCreateRequest
     * @request POST:/api/Holiday/requests
     * @secure
     */
    holidayCreateRequest: (
      data: CreateHolidayRequestDto,
      params: RequestParams = {},
    ) =>
      this.request<HolidayRequestResponseDto, any>({
        path: `/api/Holiday/requests`,
        method: "POST",
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Holiday
     * @name HolidayGetRequests
     * @request GET:/api/Holiday/requests
     * @secure
     */
    holidayGetRequests: (
      query?: {
        /** @format guid */
        userId?: string | null;
      },
      params: RequestParams = {},
    ) =>
      this.request<HolidayRequestResponseDto[], any>({
        path: `/api/Holiday/requests`,
        method: "GET",
        query: query,
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Holiday
     * @name HolidayApproveRequest
     * @request PATCH:/api/Holiday/requests/{id}/approve
     * @secure
     */
    holidayApproveRequest: (id: string, params: RequestParams = {}) =>
      this.request<HolidayRequestResponseDto, any>({
        path: `/api/Holiday/requests/${id}/approve`,
        method: "PATCH",
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Holiday
     * @name HolidayRejectRequest
     * @request PATCH:/api/Holiday/requests/{id}/reject
     * @secure
     */
    holidayRejectRequest: (id: string, params: RequestParams = {}) =>
      this.request<HolidayRequestResponseDto, any>({
        path: `/api/Holiday/requests/${id}/reject`,
        method: "PATCH",
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Holiday
     * @name HolidayCancelRequest
     * @request PATCH:/api/Holiday/requests/{id}/cancel
     * @secure
     */
    holidayCancelRequest: (id: string, params: RequestParams = {}) =>
      this.request<HolidayRequestResponseDto, any>({
        path: `/api/Holiday/requests/${id}/cancel`,
        method: "PATCH",
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Holiday
     * @name HolidayGetTeamCalendar
     * @request GET:/api/Holiday/calendar
     * @secure
     */
    holidayGetTeamCalendar: (
      query?: {
        /** @format date */
        from?: string | null;
        /** @format date */
        to?: string | null;
      },
      params: RequestParams = {},
    ) =>
      this.request<TeamCalendarEntryDto[], any>({
        path: `/api/Holiday/calendar`,
        method: "GET",
        query: query,
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags HolidayTransfer
     * @name HolidayTransferTransferDays
     * @request POST:/api/HolidayTransfer
     * @secure
     */
    holidayTransferTransferDays: (
      data: TransferHolidayDaysDto,
      params: RequestParams = {},
    ) =>
      this.request<HolidayTransferResponseDto, any>({
        path: `/api/HolidayTransfer`,
        method: "POST",
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Presets
     * @name PresetsGetAgreements
     * @request GET:/api/Presets/GetAgreements
     * @secure
     */
    presetsGetAgreements: (params: RequestParams = {}) =>
      this.request<VacationAgreementResponseDto[], any>({
        path: `/api/Presets/GetAgreements`,
        method: "GET",
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Presets
     * @name PresetsCreateAgreement
     * @request POST:/api/Presets/CreateAgreement
     * @secure
     */
    presetsCreateAgreement: (
      data: CreateVacationAgreementDto,
      params: RequestParams = {},
    ) =>
      this.request<VacationAgreementResponseDto, any>({
        path: `/api/Presets/CreateAgreement`,
        method: "POST",
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Presets
     * @name PresetsUpdateAgreement
     * @request PUT:/api/Presets/UpdateAgreement
     * @secure
     */
    presetsUpdateAgreement: (
      data: UpdateVacationAgreementDto,
      query?: {
        /** @format guid */
        id?: string;
      },
      params: RequestParams = {},
    ) =>
      this.request<boolean, any>({
        path: `/api/Presets/UpdateAgreement`,
        method: "PUT",
        query: query,
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Presets
     * @name PresetsDeleteAgreement
     * @request DELETE:/api/Presets/DeleteAgreement
     * @secure
     */
    presetsDeleteAgreement: (
      query?: {
        /** @format guid */
        id?: string;
      },
      params: RequestParams = {},
    ) =>
      this.request<boolean, any>({
        path: `/api/Presets/DeleteAgreement`,
        method: "DELETE",
        query: query,
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Presets
     * @name PresetsGetClosedDays
     * @request GET:/api/Presets/GetClosedDays
     * @secure
     */
    presetsGetClosedDays: (params: RequestParams = {}) =>
      this.request<ClosedDayDto[], any>({
        path: `/api/Presets/GetClosedDays`,
        method: "GET",
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Presets
     * @name PresetsCreateClosedDay
     * @request POST:/api/Presets/CreateClosedDay
     * @secure
     */
    presetsCreateClosedDay: (
      data: UpsertClosedDayDto,
      params: RequestParams = {},
    ) =>
      this.request<ClosedDayDto, any>({
        path: `/api/Presets/CreateClosedDay`,
        method: "POST",
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Presets
     * @name PresetsUpdateClosedDay
     * @request PUT:/api/Presets/UpdateClosedDay
     * @secure
     */
    presetsUpdateClosedDay: (
      data: UpsertClosedDayDto,
      query?: {
        /** @format guid */
        id?: string;
      },
      params: RequestParams = {},
    ) =>
      this.request<boolean, any>({
        path: `/api/Presets/UpdateClosedDay`,
        method: "PUT",
        query: query,
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Presets
     * @name PresetsDeleteClosedDay
     * @request DELETE:/api/Presets/DeleteClosedDay
     * @secure
     */
    presetsDeleteClosedDay: (
      query?: {
        /** @format guid */
        id?: string;
      },
      params: RequestParams = {},
    ) =>
      this.request<boolean, any>({
        path: `/api/Presets/DeleteClosedDay`,
        method: "DELETE",
        query: query,
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Presets
     * @name PresetsSyncHolidays
     * @request POST:/api/Presets/SyncHolidays
     * @secure
     */
    presetsSyncHolidays: (
      query?: {
        /** @format int32 */
        year?: number;
        /** @default "DK" */
        countryCode?: string;
      },
      params: RequestParams = {},
    ) =>
      this.request<number, any>({
        path: `/api/Presets/SyncHolidays`,
        method: "POST",
        query: query,
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Auth
     * @name AuthLogin
     * @request POST:/api/Auth/login
     * @secure
     */
    authLogin: (data: LoginRequestDto, params: RequestParams = {}) =>
      this.request<AuthResponseDto, ProblemDetails>({
        path: `/api/Auth/login`,
        method: "POST",
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags Auth
     * @name AuthChangePassword
     * @request POST:/api/Auth/change-password
     * @secure
     */
    authChangePassword: (
      data: ChangePasswordRequestDto,
      params: RequestParams = {},
    ) =>
      this.request<void, ProblemDetails>({
        path: `/api/Auth/change-password`,
        method: "POST",
        body: data,
        secure: true,
        type: ContentType.Json,
        ...params,
      }),

    /**
     * No description
     *
     * @tags User
     * @name UserGetUsers
     * @request GET:/api/User
     * @secure
     */
    userGetUsers: (params: RequestParams = {}) =>
      this.request<UserResponseDto[], any>({
        path: `/api/User`,
        method: "GET",
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags User
     * @name UserCreateUser
     * @request POST:/api/User
     * @secure
     */
    userCreateUser: (data: CreateUserRequestDto, params: RequestParams = {}) =>
      this.request<UserResponseDto, ProblemDetails>({
        path: `/api/User`,
        method: "POST",
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags User
     * @name UserGetUserById
     * @request GET:/api/User/{id}
     * @secure
     */
    userGetUserById: (id: string, params: RequestParams = {}) =>
      this.request<UserResponseDto, ProblemDetails>({
        path: `/api/User/${id}`,
        method: "GET",
        secure: true,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags User
     * @name UserUpdateUser
     * @request PUT:/api/User/{id}
     * @secure
     */
    userUpdateUser: (
      id: string,
      data: UpdateUserRequestDto,
      params: RequestParams = {},
    ) =>
      this.request<UserResponseDto, ProblemDetails>({
        path: `/api/User/${id}`,
        method: "PUT",
        body: data,
        secure: true,
        type: ContentType.Json,
        format: "json",
        ...params,
      }),

    /**
     * No description
     *
     * @tags User
     * @name UserDeactivateUser
     * @request DELETE:/api/User/{id}
     * @secure
     */
    userDeactivateUser: (id: string, params: RequestParams = {}) =>
      this.request<void, ProblemDetails>({
        path: `/api/User/${id}`,
        method: "DELETE",
        secure: true,
        ...params,
      }),

    /**
     * No description
     *
     * @tags User
     * @name UserResetPassword
     * @request POST:/api/User/{id}/reset-password
     * @secure
     */
    userResetPassword: (
      id: string,
      data: ResetPasswordRequestDto,
      params: RequestParams = {},
    ) =>
      this.request<void, ProblemDetails>({
        path: `/api/User/${id}/reset-password`,
        method: "POST",
        body: data,
        secure: true,
        type: ContentType.Json,
        ...params,
      }),
  };
}
