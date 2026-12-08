FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0-resolute@sha256:df45bb838cf806ad4436aac1bf2246187824dd6b87c7c6d08b35238a33a57112 AS build

ARG TARGETARCH
ARG MinVerVersionOverride

WORKDIR /source

RUN test -n "$MinVerVersionOverride" || { echo "MinVerVersionOverride is required because the build context has no Git metadata." >&2; exit 1; }

COPY Directory.Build.props Directory.Packages.props ./
COPY Valleysoft.Dredge/*.csproj Valleysoft.Dredge/
COPY Valleysoft.Dredge.Analyzers/*.csproj Valleysoft.Dredge.Analyzers/
RUN dotnet restore -a $TARGETARCH Valleysoft.Dredge/*.csproj

COPY Valleysoft.Dredge/ Valleysoft.Dredge/
COPY Valleysoft.Dredge.Analyzers/ Valleysoft.Dredge.Analyzers/
RUN dotnet publish Valleysoft.Dredge/*.csproj -f "$(dotnet msbuild Valleysoft.Dredge/*.csproj -getProperty:DredgeTargetFramework)" -o /app -a $TARGETARCH --no-self-contained --no-restore


FROM mcr.microsoft.com/dotnet/runtime:11.0-resolute-chiseled@sha256:76ac89508c26cd59ac899dcc66026ffec16e30ea32ffb39d357b33ce0ad50ac6
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["./dredge"]
