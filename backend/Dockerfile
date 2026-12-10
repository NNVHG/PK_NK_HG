FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Sao chép solution và các tệp .csproj trước để tận dụng layer cache khi restore
COPY DentalClinic.sln ./
COPY src/Dental.Domain/Dental.Domain.csproj src/Dental.Domain/
COPY src/Dental.Application/Dental.Application.csproj src/Dental.Application/
COPY src/Dental.Infrastructure/Dental.Infrastructure.csproj src/Dental.Infrastructure/
COPY src/Dental.Api/Dental.Api.csproj src/Dental.Api/
RUN dotnet restore src/Dental.Api/Dental.Api.csproj

# Sao chép toàn bộ mã nguồn tầng src và publish bản Release
COPY src/ src/
RUN dotnet publish src/Dental.Api/Dental.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV TZ=Asia/Ho_Chi_Minh \
    DOTNET_EnableDiagnostics=0

# Tạo sẵn thư mục lưu ảnh upload runtime với quyền cho user app
RUN mkdir -p /app/uploads/images && chown -R app:app /app

COPY --from=build --chown=app:app /app/publish ./

USER app
EXPOSE 8080

ENTRYPOINT ["sh", "-c", "exec dotnet Dental.Api.dll --urls http://0.0.0.0:${PORT:-8080}"]
