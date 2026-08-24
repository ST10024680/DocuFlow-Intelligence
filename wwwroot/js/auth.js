import { initializeApp } from "https://www.gstatic.com/firebasejs/11.3.1/firebase-app.js";
import {
    getAuth,
    GoogleAuthProvider,
    GithubAuthProvider,
    signInWithPopup,
    createUserWithEmailAndPassword,
    signInWithEmailAndPassword,
    sendPasswordResetEmail,
    signOut
} from "https://www.gstatic.com/firebasejs/11.3.1/firebase-auth.js";

const container = document.querySelector('.container');
const loginLink = document.querySelector('.SignInLink');
const registerLink = document.querySelector('.SignUpLink');

if (registerLink) {
    registerLink.addEventListener('click', (e) => {
        e.preventDefault();
        container?.classList.add('active');
    });
}

if (loginLink) {
    loginLink.addEventListener('click', (e) => {
        e.preventDefault();
        container?.classList.remove('active');
    });
}

function togglePassword(toggleId, inputId) {
    const toggle = document.getElementById(toggleId);
    const input = document.getElementById(inputId);

    if (!toggle || !input) return;

    toggle.addEventListener('click', function () {
        if (input.type === 'password') {
            input.type = 'text';
            this.setAttribute('name', 'lock-open-alt');
        } else {
            input.type = 'password';
            this.setAttribute('name', 'lock-alt');
        }
    });
}

togglePassword('togglePassword', 'pass1');
togglePassword('togglePassword2', 'pass2');
togglePassword('togglePassword3', 'pass3');

const forgotLink = document.getElementById('forgotLink');
const forgotOverlay = document.getElementById('forgotOverlay');
const forgotClose = document.getElementById('forgotClose');
const sendOtpBtn = document.getElementById('sendOtpBtn');
const okBtn = document.getElementById('okBtn');
const step1 = document.getElementById('step1');
const step2 = document.getElementById('step2');

forgotLink?.addEventListener('click', (e) => {
    e.preventDefault();
    if (step1) step1.style.display = 'block';
    if (step2) step2.style.display = 'none';
    forgotOverlay?.classList.add('active');
});

forgotClose?.addEventListener('click', () => {
    forgotOverlay?.classList.remove('active');
});

forgotOverlay?.addEventListener('click', function (e) {
    if (e.target === this) {
        this.classList.remove('active');
    }
});

const firebaseConfig = {
    apiKey: "YOUR_FIREBASE_API_KEY",
    authDomain: "YOUR_FIREBASE_AUTH_DOMAIN",
    projectId: "YOUR_FIREBASE_PROJECT_ID",
    storageBucket: "YOUR_FIREBASE_STORAGE_BUCKET",
    messagingSenderId: "YOUR_FIREBASE_MESSAGING_SENDER_ID",
    appId: "YOUR_FIREBASE_APP_ID",
    measurementId: "YOUR_FIREBASE_MEASUREMENT_ID"
};

const app = initializeApp(firebaseConfig);
const auth = getAuth(app);

async function setServerSession(email) {
    const tokenField = document.querySelector('input[name="__RequestVerificationToken"]');

    const response = await fetch('/Account/Login?handler=Session', {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
            ...(tokenField ? { 'RequestVerificationToken': tokenField.value } : {})
        },
        body: JSON.stringify({ email })
    });

    const result = await response.json().catch(() => null);

    if (!response.ok || !result?.success) {
        throw new Error(result?.message || 'Unable to create server session.');
    }

    return result;
}

function redirectAfterLogin(result) {
    const target = result?.redirectUrl || '/Home';
    window.location.href = target;
}

sendOtpBtn?.addEventListener('click', async function () {
    const email = document.getElementById('Emailspace')?.value?.trim();

    if (!email) {
        alert('Please enter your email address.');
        return;
    }

    try {
        await sendPasswordResetEmail(auth, email);

        if (step1) step1.style.display = 'none';
        if (step2) step2.style.display = 'block';
    } catch (error) {
        alert('Error: ' + (error.message || 'Unable to send password reset email.'));
    }
});

okBtn?.addEventListener('click', function () {
    forgotOverlay?.classList.remove('active');

    if (step1) step1.style.display = 'block';
    if (step2) step2.style.display = 'none';
});

document.getElementById('register-btn')?.addEventListener('click', async function (event) {
    event.preventDefault();

    const email = document.getElementById('email2')?.value?.trim();
    const password = document.getElementById('pass2')?.value || '';
    const confirmPassword = document.getElementById('pass3')?.value || '';

    if (!email) {
        alert('Please enter your email address.');
        return;
    }

    const errors = [];

    if (password.length < 6) errors.push('• Minimum of 6 characters');
    if (!/[A-Z]/.test(password)) errors.push('• At least one uppercase letter');
    if (!/[a-z]/.test(password)) errors.push('• At least one lowercase letter');
    if (!/[0-9]/.test(password)) errors.push('• At least one number');
    if (!/[\^$*.\[\]{}()?"!@#%&/\\,><':;|_~`+\-=]/.test(password)) errors.push('• At least one special character');

    if (errors.length > 0) {
        alert('Password must have:\n' + errors.join('\n'));
        return;
    }

    if (password !== confirmPassword) {
        alert('Passwords do not match.');
        return;
    }

    try {
        const userCredential = await createUserWithEmailAndPassword(auth, email, password);
        const result = await setServerSession(userCredential.user.email || email);
        redirectAfterLogin(result);
    } catch (error) {
        if (error.code === 'auth/email-already-in-use') {
            alert('An account with this email already exists.');
        } else {
            alert(error.message || 'Registration failed.');
        }
    }
});

document.getElementById('login-btn')?.addEventListener('click', async function (event) {
    event.preventDefault();

    const email = document.getElementById('email1')?.value?.trim();
    const password = document.getElementById('pass1')?.value || '';

    if (!email || !password) {
        alert('Please enter both email and password.');
        return;
    }

    try {
        const userCredential = await signInWithEmailAndPassword(auth, email, password);
        const result = await setServerSession(userCredential.user.email || email);
        redirectAfterLogin(result);
    } catch (error) {
        alert('Login failed: ' + (error.message || 'Unable to sign in.'));
    }
});

const googleProvider = new GoogleAuthProvider();

document.getElementById('google-btn')?.addEventListener('click', async function () {
    try {
        const result = await signInWithPopup(auth, googleProvider);
        const sessionResult = await setServerSession(result.user.email || 'google-user');
        redirectAfterLogin(sessionResult);
    } catch (error) {
        alert('Google login failed: ' + (error.message || 'Unable to sign in with Google.'));
    }
});

const githubProvider = new GithubAuthProvider();

document.getElementById('github-btn')?.addEventListener('click', async function () {
    try {
        const result = await signInWithPopup(auth, githubProvider);
        const sessionResult = await setServerSession(result.user.email || 'github-user');
        redirectAfterLogin(sessionResult);
    } catch (error) {
        alert('Github login failed: ' + (error.message || 'Unable to sign in with GitHub.'));
    }
});

window.ricohFirebaseLogout = async function () {
    try {
        await fetch('/Account/Login?handler=Logout', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            }
        });
    } catch (_) {
    }

    try {
        await signOut(auth);
    } catch (_) {
    }

    window.location.href = '/Account/Login';
};

// ===== ADMIN LOGIN =====

// Open overlay
document.querySelector('.icon.admin')?.addEventListener('click', function () {
    document.getElementById('adminOverlay')?.classList.add('active');
});

// Close overlay — just closes and resets
document.getElementById('adminClose')?.addEventListener('click', function () {
    document.getElementById('adminOverlay')?.classList.remove('active');

    // Reset everything back to the form
    document.querySelectorAll('.admin-input-box').forEach(box => box.style.display = 'block');
    document.getElementById('adminLoginBtn').style.display = 'block';
    document.querySelector('#adminStep1 h2').style.display = 'block';
    document.querySelector('#adminStep1 > p').style.display = 'block';
    document.getElementById('adminLoader').style.display = 'none';

    // Clear inputs
    document.getElementById('adminUsername').value = '';
    document.getElementById('adminEmail').value = '';
    document.getElementById('adminCompany').value = '';
    document.getElementById('adminReason').value = '';
});

// Login button — hides form, shows loader
document.getElementById('adminLoginBtn')?.addEventListener('click', function () {
    const u = document.getElementById('adminUsername').value.trim();
    const e = document.getElementById('adminEmail').value.trim();
    const c = document.getElementById('adminCompany').value.trim();
    const r = document.getElementById('adminReason').value.trim();

    if (!u || !e || !c || !r) {
        alert('Please fill in all fields.');
        return;
    }

    // Hide fields, heading, subtitle and button
    document.querySelectorAll('.admin-input-box').forEach(box => box.style.display = 'none');
    document.getElementById('adminLoginBtn').style.display = 'none';
    document.querySelector('#adminStep1 h2').style.display = 'none';
    document.querySelector('#adminStep1 > p').style.display = 'none';

    // Show loader
    document.getElementById('adminLoader').style.display = 'block';

    const statusText = document.getElementById('adminStatusText');
    statusText.textContent = 'Waiting for approval...';
    statusText.style.color = '#ffffff';

    setTimeout(() => {
        statusText.textContent = 'Request Approved ✓';
        statusText.style.color = '#4ade80';
    }, 3000);

    setTimeout(() => {
        statusText.textContent = 'Logging in...';
        statusText.style.color = '#ffffff';
    }, 5000);

    setTimeout(async () => {
        try {
            const tokenField = document.querySelector('input[name="__RequestVerificationToken"]');
            const response = await fetch('/Account/Login?handler=AdminSession', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    ...(tokenField ? { 'RequestVerificationToken': tokenField.value } : {})
                },
                body: JSON.stringify({
                    username: u,
                    email: e,
                    company: c,
                    reason: r
                })
            });
            const result = await response.json().catch(() => null);
            if (!response.ok || !result?.success) {
                throw new Error(result?.message || 'Admin session could not be created.');
            }
            window.location.href = result.redirectUrl || '/AdminHomePage';
        } catch (error) {
            statusText.textContent = error.message || 'Admin login failed.';
            statusText.style.color = '#ff9db6';
            document.getElementById('adminLoginBtn').style.display = 'block';
        }
    }, 7000);
});