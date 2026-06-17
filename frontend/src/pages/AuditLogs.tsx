import { useEffect, useState, useCallback } from 'react';
import {
  Typography,
  Box,
  Chip,
  IconButton,
  Tooltip,
} from '@mui/material';
import ComputerIcon from '@mui/icons-material/Computer';
import { useNavigate } from 'react-router-dom';
import { DataGrid } from '@mui/x-data-grid';
import type { GridColDef, GridPaginationModel, GridSortModel } from '@mui/x-data-grid';
import { api } from '../services/api';

interface AuditLog {
  id: string;
  userId: string | null;
  user: { username: string } | null;
  action: string;
  entityType: string;
  entityId: string | null;
  timestamp: string;
  ipAddress: string;
}

export default function AuditLogs() {
  const navigate = useNavigate();
  const [rows, setRows] = useState<AuditLog[]>([]);
  const [loading, setLoading] = useState(true);
  const [paginationModel, setPaginationModel] = useState<GridPaginationModel>({
    page: 0,
    pageSize: 10,
  });
  const [sortModel, setSortModel] = useState<GridSortModel>([
    { field: 'timestamp', sort: 'desc' },
  ]);

  const fetchLogs = useCallback(async () => {
    try {
      setLoading(true);
      const response = await api.get<AuditLog[]>('/auditlogs');
      setRows(response.data);
    } catch (err) {
      console.error('Failed to fetch audit logs', err);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    fetchLogs();
    const interval = setInterval(fetchLogs, 30000);
    return () => clearInterval(interval);
  }, [fetchLogs]);

  const getActionColor = (action: string) => {
    switch (action) {
      case 'login': return 'success';
      case 'logout': return 'default';
      case 'remote_access_start': return 'info';
      case 'device_approve': return 'success';
      case 'device_block': return 'error';
      default: return 'default';
    }
  };

  const columns: GridColDef<AuditLog>[] = [
    {
      field: 'timestamp',
      headerName: 'Дата и время',
      width: 170,
      valueFormatter: (value: string) => new Date(value).toLocaleString(),
    },
    {
      field: 'user',
      headerName: 'Пользователь',
      width: 120,
      valueGetter: (_value, row) => row.user?.username ?? 'Система',
    },
    {
      field: 'action',
      headerName: 'Действие',
      width: 160,
      renderCell: (params) => (
        <Chip
          label={params.value as string}
          color={getActionColor(params.value as string) as 'success' | 'info' | 'error' | 'default'}
          size="small"
        />
      ),
    },
    {
      field: 'entityType',
      headerName: 'Тип сущности',
      width: 120,
    },
    {
      field: 'entityId',
      headerName: 'ID сущности',
      width: 280,
      renderCell: (params) => {
        const row = params.row as AuditLog;
        const isWorkstation = row.entityType === 'Workstation' && row.entityId;
        return (
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
            <span style={{ opacity: 0.7, fontFamily: 'monospace', fontSize: '0.8rem' }}>
              {row.entityId ?? '—'}
            </span>
            {isWorkstation && (
              <Tooltip title="Открыть станцию">
                <IconButton
                  size="small"
                  color="primary"
                  onClick={() => navigate(`/workstations/${row.entityId}`)}
                >
                  <ComputerIcon fontSize="small" />
                </IconButton>
              </Tooltip>
            )}
          </Box>
        );
      },
    },
    {
      field: 'ipAddress',
      headerName: 'IP-адрес',
      width: 130,
    },
  ];

  return (
    <Box>
      <Box sx={{ mb: 4 }}>
        <Typography variant="h4" sx={{ mb: 0.5 }}>
          Журнал событий безопасности
        </Typography>
        <Typography variant="body2" color="text.secondary">
          История действий пользователей и системы
        </Typography>
      </Box>

      <DataGrid
        rows={rows}
        columns={columns}
        loading={loading}
        paginationModel={paginationModel}
        onPaginationModelChange={setPaginationModel}
        pageSizeOptions={[5, 10, 25, 50]}
        sortModel={sortModel}
        onSortModelChange={setSortModel}
        disableRowSelectionOnClick
        density="comfortable"
        sx={{ border: 'none' }}
      />
    </Box>
  );
}
