# 🛍️ ShopSphere – Modern E-Commerce Platform

**ShopSphere** is a modern, full-stack e-commerce application designed to provide a smooth and secure online shopping experience. It features a responsive Angular frontend and a powerful ASP.NET Core Web API backend.

The platform includes customer shopping functionality, secure authentication, role-based authorization, product management, order processing, and a comprehensive admin dashboard.

## 🚀 Features

### 👤 User Features
- Welcome / Landing Page
- User Registration
- Secure User Login
- JWT Authentication
- Role-Based Access Control
- Browse Products
- Product Details
- Shopping Cart
- Add and Manage Cart Items
- Place Orders
- View Personal Orders
- User Profile Management

### 🛡️ Admin Dashboard
- Admin Dashboard with Statistics
- Order Management
- Manage Users
- Add New Products
- Update Products
- Delete Products
- Category Management
- View and Manage All Orders
- Manage Product Inventory
- Monitor Store Activities

### 🔐 Authentication & Security
- JWT-Based Authentication
- Role-Based Authorization
- Protected Routes
- Secure API Endpoints
- Admin and Customer Permissions

### 🛒 E-Commerce Functionality
- Product Catalog
- Product Search and Filtering
- Category-Based Products
- Shopping Cart Management
- Order Processing
- Stock Management
- Order Status Management

## 🛠️ Technology Stack

### Frontend
- Angular 22
- TypeScript
- HTML5
- CSS3
- Bootstrap / Custom CSS
- Angular Router
- Angular Services
- HTTP Client

### Backend
- ASP.NET Core Web API
- C#
- Entity Framework Core
- ASP.NET Core Identity
- JWT Authentication
- RESTful API Architecture

### Database
- Microsoft SQL Server
- SQL Server LocalDB

### Development Tools
- Visual Studio
- Visual Studio Code
- Git
- GitHub
- Postman

## 🏗️ Project Architecture

ShopSphere follows a client-server architecture:

```text
ShopSphere/
│
├── ShopSphere.API/
│   ├── Controllers/
│   ├── Models/
│   ├── DTOs/
│   ├── Data/
│   ├── Services/
│   └── Program.cs
│
└── shopsphere-ui/
    ├── src/
    │   └── app/
    │       ├── core/
    │       ├── shared/
    │       ├── features/
    │       └── models/
    ├── public/
    └── package.json
```

## ⚙️ Installation & Setup

### 1. Clone the Frontend Repository

```bash
git clone https://github.com/MrAliCodes/ShopSphere-Frontend.git
```

### 2. Navigate to Project Folder

```bash
cd ShopSphere-Frontend
```

### 3. Install Dependencies

```bash
npm install
```

### 4. Configure API URL

Update your Angular environment configuration:

```typescript
export const environment = {
  production: false,
  apiUrl: 'https://localhost:7129/api'
};
```

### 5. Run Angular Application

```bash
ng serve
```

Open your browser:

```text
http://localhost:4200
```

## 🔑 User Roles

| Role | Permissions |
|---|---|
| Admin | Full access to administration, products, categories, users, and orders |
| Customer | Browse products, manage cart, and place and view personal orders |

## 🔌 Backend Configuration

The backend is built using ASP.NET Core Web API.

To run the backend:

1. Open the backend solution in Visual Studio.
2. Configure the SQL Server connection string.
3. Apply Entity Framework migrations.
4. Run the ASP.NET Core Web API project.
5. Configure the frontend API URL if necessary.

## 🎯 Project Goals

- Build a complete full-stack e-commerce application.
- Implement secure authentication and authorization.
- Develop a professional admin dashboard.
- Practice real-world Angular and ASP.NET Core development.
- Create a scalable and maintainable application architecture.

## 👨‍💻 Developer

**Ali Shah**

Full Stack Developer | Angular | ASP.NET Core Web API

GitHub: [@MrAliCodes](https://github.com/MrAliCodes)

## 📄 License

This project is developed for learning and portfolio purposes.

---

⭐ If you find this project interesting, feel free to explore the repository!
