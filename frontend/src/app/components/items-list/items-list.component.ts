import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, Validators, ReactiveFormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../services/auth.service';
import { ItemService, Item, ItemUpsert } from '../../services/item.service';

@Component({
  selector: 'app-items-list',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './items-list.component.html',
  styleUrls: ['./items-list.component.css']
})
export class ItemsListComponent implements OnInit {
  authService = inject(AuthService);
  private itemService = inject(ItemService);
  private router = inject(Router);
  private fb = inject(FormBuilder);

  items = signal<Item[]>([]);
  isLoading = signal<boolean>(false);
  isModalOpen = signal<boolean>(false);
  modalTitle = signal<string>('');
  editingItemId = signal<number | null>(null);
  
  // Toast notifications state
  toast = signal<{ message: string; type: 'success' | 'error' } | null>(null);
  private toastTimeout: any;

  itemForm: FormGroup;

  constructor() {
    this.itemForm = this.fb.group({
      name: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(200)]],
      description: ['', [Validators.maxLength(1000)]],
      price: [0.01, [Validators.required, Validators.min(0.01)]]
    });
  }

  ngOnInit() {
    this.loadItems();
  }

  loadItems() {
    this.isLoading.set(true);
    this.itemService.getItems().subscribe({
      next: (data) => {
        this.items.set(data);
        this.isLoading.set(false);
      },
      error: (err) => {
        this.isLoading.set(false);
        this.showToast('Failed to load items. Check database connection.', 'error');
      }
    });
  }

  showToast(message: string, type: 'success' | 'error' = 'success') {
    if (this.toastTimeout) {
      clearTimeout(this.toastTimeout);
    }
    this.toast.set({ message, type });
    this.toastTimeout = setTimeout(() => {
      this.toast.set(null);
    }, 3000);
  }

  openAddModal() {
    if (!this.authService.isAdmin()) return;
    this.editingItemId.set(null);
    this.modalTitle.set('Add New Item');
    this.itemForm.reset({ name: '', description: '', price: 1.00 });
    this.isModalOpen.set(true);
  }

  openEditModal(item: Item) {
    if (!this.authService.isAdmin()) return;
    this.editingItemId.set(item.id);
    this.modalTitle.set('Edit Item');
    this.itemForm.patchValue({
      name: item.name,
      description: item.description,
      price: item.price
    });
    this.isModalOpen.set(true);
  }

  closeModal() {
    this.isModalOpen.set(false);
    this.itemForm.reset();
  }

  onSaveItem() {
    if (this.itemForm.invalid || !this.authService.isAdmin()) {
      return;
    }

    const itemData: ItemUpsert = this.itemForm.value;
    const editId = this.editingItemId();

    if (editId !== null) {
      // Update existing item
      this.itemService.updateItem(editId, itemData).subscribe({
        next: (updatedItem) => {
          this.items.update(list => list.map(item => item.id === editId ? updatedItem : item));
          this.showToast('Item updated successfully.', 'success');
          this.closeModal();
        },
        error: (err) => {
          this.showToast(err.error?.message || 'Failed to update item.', 'error');
        }
      });
    } else {
      // Add new item
      this.itemService.addItem(itemData).subscribe({
        next: (newItem) => {
          this.items.update(list => [...list, newItem]);
          this.showToast('Item created successfully.', 'success');
          this.closeModal();
        },
        error: (err) => {
          this.showToast(err.error?.message || 'Failed to create item.', 'error');
        }
      });
    }
  }

  onDeleteItem(id: number) {
    if (!this.authService.isAdmin()) return;
    
    if (confirm('Are you sure you want to delete this item?')) {
      this.itemService.deleteItem(id).subscribe({
        next: () => {
          this.items.update(list => list.filter(item => item.id !== id));
          this.showToast('Item deleted successfully.', 'success');
        },
        error: (err) => {
          this.showToast('Failed to delete item.', 'error');
        }
      });
    }
  }

  onLogout() {
    this.authService.logout();
    this.router.navigate(['/login']);
  }
}
