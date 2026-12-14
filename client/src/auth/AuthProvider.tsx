import {
    createContext,
    useContext,
    useEffect,
    useState,
    type ReactNode,
} from "react";
import { MyApi } from "../api/client";
import type {LoginRequestDto} from "@/api/Api.ts";

export interface AuthUser{
    name: string;
    role: string;
}

interface AuthContextValue{
    token: string | null;
    user: AuthUser | null;
    mustChangePassword: boolean;
    login: (request: LoginRequestDto) => Promise<void>;
    completePasswordChange: () => void;
    logout: () => void;
}

const MUST_CHANGE_PASSWORD_KEY = 'mustChangePassword';

const AuthContext = createContext<AuthContextValue | null>(null);

const NAME_CLAIM = 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name';
const ROLE_CLAIM = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role'; 

function parseJwtUser(token: string) : AuthUser | null {
    try {
        const payloadPart = token.split('.')[1];
        if (!payloadPart) return null;
        
        // JWT uses Base64Url (- and _ instead of + and /) 
        const base64 = payloadPart.replace(/-/g, '+').replace(/_/g, '/');
        const payload = JSON.parse(atob(base64));
        
        // Discard tokens that have expired on initialization
        if (typeof payload.exp === 'number' && payload.exp * 1000 <= Date.now()) {
            return null;
        }
        
        const name = payload[NAME_CLAIM];
        const role = payload[ROLE_CLAIM];
        if (!name || !role) return null;
        
        return {name, role};
    }catch {
        return null;
    }
}
    
export function AuthProvider ({ children }: {children: ReactNode}) {
    const [token, setToken] = useState<string | null>(() => {
        const stored = sessionStorage.getItem('token');
            if (!stored || !parseJwtUser(stored)) {
                sessionStorage.removeItem('token');
                // Clear stale forced-change flag when no valid JWT exists in sessionStorage
                sessionStorage.removeItem(MUST_CHANGE_PASSWORD_KEY);
                return null;
            }
            MyApi.setSecurityData(stored)
            return stored;
    });

    // Persist mustChangePassword in sessionStorage so page reloads cannot bypass the password-change screen
    const [mustChangePassword, setMustChangePassword] = useState<boolean>(() => {
        const storedToken = sessionStorage.getItem('token');
        if (!storedToken || !parseJwtUser(storedToken)) {
            return false;
        }
        return sessionStorage.getItem(MUST_CHANGE_PASSWORD_KEY) === 'true';
    });
    
    const user = token ? parseJwtUser(token) : null;

    useEffect(() => {
        MyApi.setSecurityData(token);
    }, [token]);
    
    async function login (request: LoginRequestDto){
        let response;
        try {
            response = await MyApi.api.authLogin(request);
        }catch (err: any) {
            if (err instanceof Response && err.status === 401){
                throw new Error('Invalid email or password.');
            }
            if (err?.status === 401) {
                throw new Error(err?.error?.message || 'Invalid email or password.');
            }
            throw new Error('Could not reach the server. Please, try again.')
        }
        
    const receivedToken = response.data.token;
        if(typeof receivedToken !== 'string' || !receivedToken) {
            throw new Error ('The server returned an invalid token.')
        }

    // Store backend mustChangePassword flag alongside JWT so AppRoutes enforces password rotation
    const requiresPasswordChange = Boolean(response.data.mustChangePassword);
    if (requiresPasswordChange) {
        sessionStorage.setItem(MUST_CHANGE_PASSWORD_KEY, 'true');
    } else {
        sessionStorage.removeItem(MUST_CHANGE_PASSWORD_KEY);
    }
        
    sessionStorage.setItem('token',receivedToken);
    MyApi.setSecurityData(receivedToken);
    setMustChangePassword(requiresPasswordChange);
    setToken(receivedToken);
    }

    // Clear the forced password-change gate after POST /api/Auth/change-password succeeds
    function completePasswordChange() {
        sessionStorage.removeItem(MUST_CHANGE_PASSWORD_KEY);
        setMustChangePassword(false);
    }
    
function logout() {
        sessionStorage.removeItem('token');
        sessionStorage.removeItem(MUST_CHANGE_PASSWORD_KEY);
        MyApi.setSecurityData(null);
        setMustChangePassword(false);
        setToken(null);
    }
    return(
        <AuthContext.Provider value={{token, user, mustChangePassword, login, completePasswordChange, logout}}>
            {children}
        </AuthContext.Provider>
    );
}

export function useAuth(){
    const context = useContext(AuthContext);
    if (!context) {
        throw new Error('useAuth must be used inside an AuthProvider');
    }
    return context;
}