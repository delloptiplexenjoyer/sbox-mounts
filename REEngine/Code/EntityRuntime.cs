using System;
using Sandbox;

namespace REEngine
{
	// A mounted prefab can outlive the scene in which its thumbnail was built.
	// Resolve the renderer on each live instance from its stable mount URL.
	public sealed class ReEntityModel : Component
	{
		[Property] public string ModelPath { get; set; }

		protected override void OnStart()
		{
			var renderer = GetComponent<ModelRenderer>();
			if ( renderer == null || string.IsNullOrEmpty( ModelPath ) ) return;
			var model = Model.Load( ModelPath );
			if ( model == null || model.IsError )
			{
				Sandbox.Internal.GlobalSystemNamespace.Log.Warning( $"RE Engine entity failed to load {ModelPath}" );
				return;
			}
			renderer.Model = model;
			var collision = GetComponent<ModelCollider>();
			if ( collision != null ) collision.Model = model;
			Sandbox.Internal.GlobalSystemNamespace.Log.Info( $"RE Engine entity spawned {ModelPath}" );
		}
	}

	public sealed class ReHealthUse : Component, Component.IPressable
	{
		[Property] public int Amount { get; set; }

		static bool ReadHealth( IPressable.Event e, out Component player, out TypeDescription type,
			out float health, out float maximum )
		{
			type = Game.TypeLibrary.GetType<Component>( "Player", true );
			player = type == null ? null : e.Source.GameObject.Root.Components.Get( type.TargetType, FindMode.EverythingInSelf );
			health = maximum = 0;
			if ( player == null || type.GetValue( player, "Health" ) is not float hp ||
				type.GetValue( player, "MaxHealth" ) is not float max ) return false;
			health = hp;
			maximum = max;
			return hp > 0 && max > 0;
		}

		IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
		{
			if ( !ReadHealth( e, out _, out _, out var hp, out var max ) ) return null;
			string hint = hp >= max ? "Health full" : Networking.IsHost ? $"Use (+{Amount} HP)" : "Touch to heal";
			return new IPressable.Tooltip( hint, "healing", null );
		}

		bool IPressable.CanPress( IPressable.Event e ) => true;

		bool IPressable.Press( IPressable.Event e )
		{
			if ( !Networking.IsHost || GameObject.IsDestroyed ||
				!ReadHealth( e, out var player, out var type, out var hp, out var max ) || hp >= max ) return false;
			type.SetValue( player, "Health", Math.Min( max, hp + Amount ) );
			GameObject.Destroy();
			return true;
		}
	}
}
