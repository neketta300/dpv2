import { useEffect, useState, useCallback } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Typography,
  Box,
  Chip,
  TextField,
  FormControl,
  InputLabel,
  Select,
  MenuItem,
  IconButton,
  Tooltip,
} from '@mui/material';
import ComputerIcon from '@mui/icons-material/Computer';
import DeleteIcon from '@mui/icons-material/Delete';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import BlockIcon from '@mui/icons-material/Block';
import { DataGrid } from '@mui/x-data-grid';
import type { GridColDef, GridPaginationModel, GridSortModel } from '@mui/x-data-grid';
import { api } from '../services/api';

interface Device {
  id: string;
  name: string;
  type: string;
  serialNumber: string;
  vendorId: string;
  productId: string;
  status: string;
  isConnected: boolean;
  notes: string;
  createdAt: string;
  updatedAt: string | null;
  workstationId: string;
  workstationName: string;
}

export default function Devices() {
  const navigate = useNavigate();
  const [rows, setRows] = useState<Device[]>([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('all');
  const [connectionFilter, setConnectionFilter] = useState<string>('all');
  const [paginationModel, setPaginationModel] = useState<GridPaginationModel>({
    page: 0,
    pageSize: 10,
  });
  const [sortModel, setSortModel] = useState<GridSortModel>([
    { field: 'updatedAt', sort: 'desc' },
  ]);

  const fetchDevices = useCallback(async () => {
    try {
      setLoading(true);
      const params = statusFilter !== 'all' ? `?status=${statusFilter}` : '';
      const response = await api.get<Device[]>(`/devices${params}`);
      setRows(response.data);
    } catch (err) {
      console.error('Failed to fetch devices', err);
    } finally {
      setLoading(false);
    }
  }, [statusFilter]);

  useEffect(() => {
    fetchDevices();
    const interval = setInterval(fetchDevices, 30000);
    return () => clearInterval(interval);
  }, [fetchDevices]);

  const getStatusChip = (status: string) => {
    const colors: Record<string, 'default' | 'warning' | 'success' | 'error'> = {
      pending: 'warning',
      approved: 'success',
      blocked: 'error',
    };
    const labels: Record<string, string> = {
      pending: 'На рассмотрении',
      approved: 'Разрешено',
      blocked: 'Запрещено',
    };
    return <Chip label={labels[status] || status} color={colors[status] || 'default'} size="small" variant="outlined" />;
  };

  const getConnectionChip = (isConnected: boolean) => (
    <Chip
      label={isConnected ? 'Подключено' : 'Отключено'}
      color={isConnected ? 'success' : 'default'}
      size="small"
      variant="outlined"
      sx={{ opacity: isConnected ? 1 : 0.6 }}
    />
  );

  const filteredRows = rows.filter((row) => {
    if (search !== '') {
      const s = search.toLowerCase();
      const matchesSearch =
        row.name.toLowerCase().includes(s) ||
        row.workstationName.toLowerCase().includes(s) ||
        row.vendorId.toLowerCase().includes(s) ||
        row.productId.toLowerCase().includes(s) ||
        row.serialNumber.toLowerCase().includes(s);
      if (!matchesSearch) return false;
    }

    const matchesConnection =
      connectionFilter === 'all'
        ? true
        : connectionFilter === 'connected'
        ? row.isConnected
        : !row.isConnected;

    return matchesConnection;
  });

  const handleNotesUpdate = async (deviceId: string, newNotes: string) => {
    try {
      await api.patch(`/devices/${deviceId}/notes`, { notes: newNotes });
      setRows((prev) =>
        prev.map((d) => (d.id === deviceId ? { ...d, notes: newNotes } : d))
      );
    } catch (err) {
      console.error('Failed to update notes', err);
      alert('Не удалось сохранить заметку');
    }
  };

  const handleDelete = async (deviceId: string, deviceName: string) => {
    if (!confirm(`Удалить устройство «${deviceName}»?`)) return;
    try {
      await api.delete(`/devices/${deviceId}`);
      setRows((prev) => prev.filter((d) => d.id !== deviceId));
    } catch (err) {
      console.error('Failed to delete device', err);
      alert('Не удалось удалить устройство');
    }
  };

  const handleApproveDevice = async (deviceId: string) => {
    try {
      await api.post(`/devices/${deviceId}/approve`);
      setRows((prev) =>
        prev.map((d) => (d.id === deviceId ? { ...d, status: 'approved' } : d))
      );
    } catch (err: any) {
      console.error('Failed to approve device', err);
      alert(err.response?.data?.message || 'Ошибка одобрения устройства');
    }
  };

  const handleBlockDevice = async (deviceId: string) => {
    try {
      await api.post(`/devices/${deviceId}/block`);
      setRows((prev) =>
        prev.map((d) => (d.id === deviceId ? { ...d, status: 'blocked' } : d))
      );
    } catch (err: any) {
      console.error('Failed to block device', err);
      alert(err.response?.data?.message || 'Ошибка блокировки устройства');
    }
  };

  const columns: GridColDef<Device>[] = [
    {
      field: 'name',
      headerName: 'Устройство',
      flex: 1,
      minWidth: 180,
    },
    {
      field: 'workstationName',
      headerName: 'Станция',
      width: 160,
      renderCell: (params) => (
        <Box
          sx={{ cursor: 'pointer', color: 'primary.main', '&:hover': { textDecoration: 'underline' } }}
          onClick={() => navigate(`/workstations/${params.row.workstationId}`)}
        >
          {params.value}
        </Box>
      ),
    },
    {
      field: 'vendorId',
      headerName: 'VID',
      width: 80,
    },
    {
      field: 'productId',
      headerName: 'PID',
      width: 80,
    },
    {
      field: 'serialNumber',
      headerName: 'Серийный номер',
      width: 120,
    },
    {
      field: 'status',
      headerName: 'Статус',
      width: 110,
      renderCell: (params) => getStatusChip(params.value),
    },
    {
      field: 'isConnected',
      headerName: 'Подключение',
      width: 100,
      renderCell: (params) => getConnectionChip(params.value),
    },
    {
      field: 'notes',
      headerName: 'Заметка',
      flex: 1,
      minWidth: 160,
      editable: true,
      renderCell: (params) => (
        <Box sx={{ width: '100%', overflow: 'hidden', textOverflow: 'ellipsis' }}>
          {params.value || '—'}
        </Box>
      ),
      renderEditCell: (params) => (
        <TextField
          size="small"
          fullWidth
          autoFocus
          defaultValue={params.value || ''}
          onBlur={(e) => {
            const newValue = e.target.value;
            if (newValue !== (params.value || '')) {
              handleNotesUpdate(params.row.id, newValue);
            }
            params.api.stopCellEditMode({ id: params.row.id, field: params.field });
          }}
          onKeyDown={(e) => {
            if (e.key === 'Enter') {
              const target = e.target as HTMLInputElement;
              const newValue = target.value;
              if (newValue !== (params.value || '')) {
                handleNotesUpdate(params.row.id, newValue);
              }
              params.api.stopCellEditMode({ id: params.row.id, field: params.field });
            }
            if (e.key === 'Escape') {
              params.api.stopCellEditMode({ id: params.row.id, field: params.field, ignoreModifications: true });
            }
          }}
          placeholder="Ваша заметка..."
        />
      ),
    },
    {
      field: 'updatedAt',
      headerName: 'Последнее изменение',
      width: 150,
      valueGetter: (_value, row) => row.updatedAt ?? row.createdAt,
      valueFormatter: (value: string) => new Date(value).toLocaleString(),
    },
    {
      field: 'actions',
      headerName: '',
      width: 140,
      sortable: false,
      filterable: false,
      renderCell: (params) => (
        <Box sx={{ display: 'flex', gap: 0.25, justifyContent: 'center', width: '100%' }}>
          {params.row.status !== 'approved' && (
            <Tooltip title="Одобрить">
              <IconButton size="small" color="success" onClick={() => handleApproveDevice(params.row.id)} sx={{ p: 0.5 }}>
                <CheckCircleIcon sx={{ fontSize: 18 }} />
              </IconButton>
            </Tooltip>
          )}
          {params.row.status !== 'blocked' && (
            <Tooltip title="Заблокировать">
              <IconButton size="small" color="error" onClick={() => handleBlockDevice(params.row.id)} sx={{ p: 0.5 }}>
                <BlockIcon sx={{ fontSize: 18 }} />
              </IconButton>
            </Tooltip>
          )}
          <Tooltip title="Открыть станцию">
            <IconButton size="small" color="primary" onClick={() => navigate(`/workstations/${params.row.workstationId}`)} sx={{ p: 0.5 }}>
              <ComputerIcon sx={{ fontSize: 18 }} />
            </IconButton>
          </Tooltip>
          <Tooltip title="Удалить устройство">
            <IconButton size="small" color="default" onClick={() => handleDelete(params.row.id, params.row.name)} sx={{ p: 0.5 }}>
              <DeleteIcon sx={{ fontSize: 18 }} />
            </IconButton>
          </Tooltip>
        </Box>
      ),
    },
  ];

  return (
    <Box>
      <Box sx={{ mb: 4 }}>
        <Typography variant="h4" sx={{ mb: 0.5 }}>
          Журнал устройств
        </Typography>
        <Typography variant="body2" color="text.secondary">
          USB-устройства и их статусы по всем станциям
        </Typography>
      </Box>

      <Box sx={{ display: 'flex', gap: 2, mb: 3, flexWrap: 'wrap' }}>
        <TextField
          placeholder="Поиск по устройству или станции..."
          size="small"
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPaginationModel((prev) => ({ ...prev, page: 0 }));
          }}
          sx={{ minWidth: 280 }}
        />
        <FormControl size="small" sx={{ minWidth: 160 }}>
          <InputLabel>Статус</InputLabel>
          <Select
            value={statusFilter}
            label="Статус"
            onChange={(e) => {
              setStatusFilter(e.target.value);
              setPaginationModel((prev) => ({ ...prev, page: 0 }));
            }}
          >
            <MenuItem value="all">Все</MenuItem>
            <MenuItem value="pending">На рассмотрении</MenuItem>
            <MenuItem value="approved">Разрешено</MenuItem>
            <MenuItem value="blocked">Запрещено</MenuItem>
          </Select>
        </FormControl>
        <FormControl size="small" sx={{ minWidth: 160 }}>
          <InputLabel>Подключение</InputLabel>
          <Select
            value={connectionFilter}
            label="Подключение"
            onChange={(e) => {
              setConnectionFilter(e.target.value);
              setPaginationModel((prev) => ({ ...prev, page: 0 }));
            }}
          >
            <MenuItem value="all">Все</MenuItem>
            <MenuItem value="connected">Подключено</MenuItem>
            <MenuItem value="disconnected">Отключено</MenuItem>
          </Select>
        </FormControl>
      </Box>

      <DataGrid
        rows={filteredRows}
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
